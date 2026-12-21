using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Books
{
    [DisallowMultipleComponent]
    public sealed class MagicBook : MonoBehaviour
    {
        [SerializeField] private MagicBookPages content;
        [SerializeField, Range(.25f, 2f)] private float turnSeconds = .8f;
        [SerializeField] private Shader paperShader;

        [Header("Levitation")]
        [SerializeField, Tooltip("裝訂環中心，跟隨攤開的書本和書頁一起浮動。")]
        private Transform pageAnchor;
        [SerializeField, Range(0f, .06f), Tooltip("上下浮動幅度，單位為公尺。")]
        private float floatAmplitude = .022f;
        [SerializeField, Range(2f, 10f), Tooltip("完成一次上下浮動所需的秒數。")]
        private float floatPeriod = 4.8f;

        private Transform cover;
        private Vector3 restPosition;
        private float phase;

        private Cauldron pot;
        private AudioSource sound;
        private int destination, inputFrame = -1;
        private float nextInput;
        private PageSurface left, right, recto, verso;
        private XRSimpleInteractable previous, next;
        private XRRayInteractor armedLeft, armedRight;
        private Font typeface;
        private bool ownsFont, dirty;
        private int spread, direction;
        private float elapsed;

        public MagicBookPages Content => content;
        public int LeftPage => spread * 2;
        public int RightPage => LeftPage + 1;
        public bool IsTurning => direction != 0;
        private int Count => content.pages.Count;
        private bool CanGoBack => spread > 0;
        private bool CanAdvance => RightPage < Count;

        private void Awake()
        {
            if (content == null || paperShader == null)
            {
                Debug.LogError("Assign the page collection and paper shader.", this);
                enabled = false;
                return;
            }

            bool isProcessingTest = gameObject.scene.path == "Assets/_ARCANA/Scenes/TestScenes/ProcessingTest.unity";
#if UNITY_EDITOR
            if (isProcessingTest)
                content = content.ForProcessingTest();
#endif
            var station = GetComponentInParent<WorkshopScale>();
            if (station != null && content.pages.Exists(p => p.IsRecipe))
            {
                pot = station.GetComponentInChildren<Cauldron>(true);
                if (pot != null) pot.Bind(content);
                // Optional stock is reserved for the standalone processing test.
                if (isProcessingTest && content.testStock > 0)
                    foreach (var stock in FindObjectsByType<MaterialInventory>(FindObjectsSortMode.None))
                        if (stock.gameObject.scene == gameObject.scene)
                            foreach (var item in content.materials)
                                if (stock.GetCount(item.storageId) == 0) stock.TryAdd(item.storageId, content.testStock);
            }
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = .55f;
            typeface = content.font;
            if (typeface == null)
            {
                typeface = Font.CreateDynamicFontFromOSFont(new[] {
                    "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC",
                    "Noto Sans CJK SC", "Microsoft YaHei", "Arial"
                }, 48);
                ownsFont = typeface != null;
                if (!ownsFont) typeface = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            // Only the open mesh moves. Its sibling is a second, closed book on the table.
            if (pageAnchor != null)
            {
                cover = pageAnchor.parent;
                restPosition = cover.localPosition;
            }
            else pageAnchor = transform;

            left = new PageSurface(pageAnchor, "Left Page", paperShader, typeface, true);
            right = new PageSurface(pageAnchor, "Right Page", paperShader, typeface, false);
            recto = new PageSurface(pageAnchor, "Turning Front", paperShader, typeface, false);
            verso = new PageSurface(pageAnchor, "Turning Back", paperShader, typeface, true);
            previous = PageTarget(left, true);
            next = PageTarget(right, false);
        }

        private void Start()
        {
            // The standalone processing test has no Shop wallet.
            if (gameObject.scene.name == "ProcessingTest" && GameManager.Instance == null)
                new GameObject("GameManager").AddComponent<GameManager>();
        }

        private XRSimpleInteractable PageTarget(PageSurface page, bool back)
        {
            var zone = new GameObject(back ? "Previous Page" : "Next Page");
            zone.transform.SetParent(pageAnchor, false);
            var box = zone.AddComponent<BoxCollider>();
            box.center = new Vector3((back ? 1 : -1) * PageSurface.Center, .015f, 0f);
            box.size = new Vector3(PageSurface.Width, .006f, PageSurface.Height);
            var target = zone.AddComponent<XRSimpleInteractable>();
            target.selectEntered.AddListener(e => Press(back, e.interactorObject as XRRayInteractor));
            target.firstHoverEntered.AddListener(_ => page.Highlight(true));
            target.lastHoverExited.AddListener(_ => page.Highlight(false));
            return target;
        }

        private void OnEnable()
        {
            content.Changed += Refresh;
            Font.textureRebuilt += FontChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (content != null) content.Changed -= Refresh;
            Font.textureRebuilt -= FontChanged;
            direction = 0;
            if (cover != null) cover.localPosition = restPosition;
            if (left == null) return;
            previous.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
            left.Hide();
            right.Hide();
            recto.Hide();
            verso.Hide();
        }

        private void OnDestroy()
        {
            left?.Dispose();
            right?.Dispose();
            recto?.Dispose();
            verso?.Dispose();
            if (ownsFont) Destroy(typeface);
            if (content != null && content.IsTestCopy) Destroy(content);
        }

        private void FontChanged(Font font)
        {
            if (font == typeface) dirty = true;
        }

        public void NextPage() => Turn(1);
        public void PreviousPage() => Turn(-1);

        private void Turn(int step)
        {
            if (!isActiveAndEnabled || IsTurning || (step > 0 ? !CanAdvance : !CanGoBack)) return;
            GoToPage((spread + step) * 2 + 1);
        }

        public void GoToPage(int number)
        {
            if (!isActiveAndEnabled || IsTurning || number < 1 || number > Count + (Count % 2 == 0 ? 1 : 0)) return;
            destination = number / 2;
            if (destination == spread) return;
            direction = destination > spread ? 1 : -1;
            elapsed = 0f;
            if (content.pageTurn != null)
                sound.PlayOneShot(content.pageTurn, content.pageTurnVolume);
            Refresh();
        }

        // Use a single XRI target per side. Each hit resolves to only one printed action.
        private int ActionAt(bool back, XRRayInteractor ray)
        {
            if (ray == null) return 0;
            if (!ray.TryGetCurrent3DRaycastHit(out var hit) ||
                hit.collider.gameObject != (back ? previous : next).gameObject) return -1;
            Vector3 p = pageAnchor.InverseTransformPoint(hit.point);
            float x = (.5f - (p.x - (back ? 1 : -1) * PageSurface.Center) / PageSurface.Width) * 960;
            float y = (.5f - p.z / PageSurface.Height) * 1331;
            var page = content.At(back ? LeftPage : RightPage);
            if (page == null) return 0;
            if (spread > 0 && y > 1150 && Mathf.Abs(x-480)<190) return 8;
            if (page.layout == MagicBookPages.Layout.Contents && Mathf.Abs(x-480)<374)
                for (int i=0; i<6; i++)
                    if (Mathf.Abs(y-(864-126*i))<57) return 1+i;
            // Match the clipped corners of the gold button in BookPaper.shader.
            float dx = Mathf.Abs(x - 480), dy = Mathf.Abs(y - 477);
            if (page.IsRecipe && !content.Known(page.recipe) && dx < 304 && dy < 70 && dx + dy < 344)
                return 7;
            return 0;
        }

        private void Press(bool back, XRRayInteractor ray)
        {
            if (IsTurning || Time.frameCount == inputFrame || Time.time < nextInput) return;
            int action = ActionAt(back, ray);
            if (action < 0) return;
            if (action == 7)
            {
                // Entering a target with an already held grip can also raise
                // selectEntered. Require a new press after aiming at this lock.
                if (ray != (back ? armedLeft : armedRight) || ray.xrController == null) return;
                var controller = ray.xrController;
                if (!controller.selectInteractionState.activatedThisFrame &&
                    !controller.activateInteractionState.activatedThisFrame) return;
            }
            inputFrame = Time.frameCount;
            if (action == 7)
            {
                var page = content.At(back ? LeftPage : RightPage);
                if (content.Unlock(page))
                {
                    nextInput = Time.time + .28f;
                    if (content.chime != null) sound.PlayOneShot(content.chime, content.volume);
                    (back ? left : right).Spark();
                }
                else
                {
                    nextInput = Time.time + .28f;
                    (back ? left : right).ShowUnlockError(GameManager.Instance == null ?
                        "Wallet unavailable" : "Not enough coins!");
                }
            }
            else if (action == 8) GoToPage(1);
            else if (action > 0) GoToPage(content.Chapter(action-1));
            else Turn(back ? -1 : 1);
        }

        private void Poll(XRSimpleInteractable target, PageSurface surface, bool back)
        {
            int action = -1;
            XRRayInteractor aimed = null;
            foreach (var hover in target.interactorsHovering)
            {
                if (!(hover is XRRayInteractor ray) || ray.hasSelection || ray.xrController == null) continue;
                action = ActionAt(back, ray);
                if (action == 7 && !ray.xrController.selectInteractionState.active &&
                    !ray.xrController.activateInteractionState.active)
                    aimed = ray;
                if (ray.xrController.activateInteractionState.activatedThisFrame)
                {
                    Press(back, ray);
                    break;
                }
            }
            if (back) armedLeft = aimed;
            else armedRight = aimed;
            surface.Focus(action);
        }

        [ContextMenu("重置圖鑑配方解鎖進度")]
        public void ResetDiscoveries() => content.ResetDiscoveries();

        private void Update()
        {
            if (cover != null)
            {
                phase = Mathf.Repeat(phase + Time.deltaTime / Mathf.Max(.1f, floatPeriod), 1f);
                float height = floatAmplitude * Mathf.Sin(phase * 2f * Mathf.PI);
                cover.position = cover.parent.TransformPoint(restPosition) + Vector3.up * height;
            }

            var keys = Keyboard.current;
            if (!IsTurning)
            {
                Poll(next, right, false);
                if (!IsTurning) Poll(previous, left, true);
                if (keys != null && inputFrame != Time.frameCount)
                {
                    if (keys.pageDownKey.wasPressedThisFrame) NextPage();
                    else if (keys.pageUpKey.wasPressedThisFrame) PreviousPage();
                    else if (keys.homeKey.wasPressedThisFrame) GoToPage(1);
                }
            }
            if (!IsTurning) return;
            elapsed += Time.deltaTime;
            if (elapsed >= turnSeconds)
            {
                spread = destination;
                direction = 0;
                Refresh();
            }
            else
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / turnSeconds);
                SetTurn(direction > 0 ? t : 1 - t);
            }
        }

        private void SetTurn(float amount)
        {
            recto.Bend(amount);
            verso.Bend(amount);
        }

        private void LateUpdate()
        {
            // A dynamic font can repack its atlas when the next sheet requests new characters.
            if (!dirty) return;
            dirty = false;
            left.RefreshText();
            right.RefreshText();
            recto.RefreshText();
            verso.RefreshText();
        }

        private void Refresh()
        {
            armedLeft = armedRight = null;
            PageSurface.StirSeconds = pot != null ? pot.StirDuration : 3;
            int first = direction < 0 ? destination * 2 : LeftPage;
            int last = direction > 0 ? destination * 2 + 1 : RightPage;
            if (first > 0) left.Print(content, first, !IsTurning && CanGoBack);
            else left.Hide();
            right.Print(content, last, !IsTurning && CanAdvance);
            if (IsTurning)
            {
                recto.Print(content, first + 1, false);
                verso.Print(content, last - 1, false);
                SetTurn(direction > 0 ? 0 : 1);
            }
            else
            {
                recto.Hide();
                verso.Hide();
            }
            previous.gameObject.SetActive(CanGoBack);
            next.gameObject.SetActive(CanAdvance || RightPage <= Count);
        }
    }
}
