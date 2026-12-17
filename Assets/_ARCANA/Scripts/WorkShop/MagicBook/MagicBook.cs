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

        private PageSurface left, right, recto, verso;
        private XRSimpleInteractable previous, next;
        private Font typeface;
        private bool ownsFont, dirty;
        private int spread, direction;
        private float elapsed;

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

        private XRSimpleInteractable PageTarget(PageSurface page, bool back)
        {
            var zone = new GameObject(back ? "Previous Page" : "Next Page");
            zone.transform.SetParent(pageAnchor, false);
            var box = zone.AddComponent<BoxCollider>();
            box.center = new Vector3((back ? 1 : -1) * PageSurface.Center, .015f, 0f);
            box.size = new Vector3(PageSurface.Width, .006f, PageSurface.Height);
            var target = zone.AddComponent<XRSimpleInteractable>();
            target.selectEntered.AddListener(_ => Turn(back ? -1 : 1));
            target.firstHoverEntered.AddListener(_ => page.Highlight(true));
            target.lastHoverExited.AddListener(_ => page.Highlight(false));
            return target;
        }

        private void OnEnable()
        {
            Font.textureRebuilt += FontChanged;
            Refresh();
        }

        private void OnDisable()
        {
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
            direction = step;
            elapsed = 0f;
            Refresh();
        }

        private static bool TriggerPressed(XRSimpleInteractable target)
        {
            foreach (var hover in target.interactorsHovering)
            {
                if (hover is XRRayInteractor ray && !ray.hasSelection && ray.xrController != null &&
                    ray.xrController.activateInteractionState.activatedThisFrame)
                    return true;
            }
            return false;
        }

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
                if ((keys != null && keys.pageDownKey.wasPressedThisFrame) || TriggerPressed(next)) NextPage();
                else if ((keys != null && keys.pageUpKey.wasPressedThisFrame) || TriggerPressed(previous)) PreviousPage();
            }
            if (!IsTurning) return;
            elapsed += Time.deltaTime;
            if (elapsed >= turnSeconds)
            {
                spread += direction;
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
            int first = direction < 0 ? LeftPage - 2 : LeftPage;
            int last = direction > 0 ? RightPage + 2 : RightPage;
            if (first > 0) left.Print(content, first, !IsTurning && CanGoBack);
            else left.Hide();
            right.Print(content, last, !IsTurning && CanAdvance);
            if (IsTurning)
            {
                recto.Print(content, first + 1, false);
                verso.Print(content, first + 2, false);
                SetTurn(direction > 0 ? 0 : 1);
            }
            else
            {
                recto.Hide();
                verso.Hide();
            }
            previous.gameObject.SetActive(CanGoBack);
            next.gameObject.SetActive(CanAdvance);
        }
    }
}
