using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    // Only the playable bottles participate. The pot samples held mouth
    // positions after XRI updates, independently of compound collider events.
    [RequireComponent(typeof(EmptyBottle))]
    public sealed class BottleContents : MonoBehaviour
    {
        [SerializeField] private PotionKind bottleKind;
        [SerializeField] private Transform mouth;
        [SerializeField] private BottleCork cork;
        [SerializeField] private MeshRenderer contents;

        public PotionKind BottleKind => bottleKind;
        public Vector3 MouthPosition => mouth.position;
        public bool IsFull => !string.IsNullOrEmpty(PotionID);
        public bool IsDeliverable => IsFull && cork != null && !cork.IsOpen;
        public GameObject PotionPrefab { get; private set; }
        public string PotionID { get; private set; }
        public Color LiquidColor { get; private set; }
        public PotionKind? FilledKind { get; private set; }

        internal enum Cue { None, WrongKind, Open, Center, Lower, Retry, Lift, Filled }
        private static readonly List<BottleContents> held = new();
        internal static IReadOnlyList<BottleContents> Held => held;
        private static readonly HashSet<BottleContents> filled = new();
        internal static IEnumerable<BottleContents> Filled => filled;

        private const float SurfaceTolerance = 0.005f;
        // Allow the mouth to drift from the stirring radius to the visible rim.
        private const float RimMargin = 0.07f;
        private EmptyBottle bottle;
        private Cauldron immersedIn;
        private bool canLift;

        private void Awake()
        {
            bottle = GetComponent<EmptyBottle>();
            contents.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            bottle.selectEntered.AddListener(OnGrab);
            bottle.selectExited.AddListener(OnRelease);
            if (bottle.isSelected) Track();
            if (IsFull) filled.Add(this);
        }

        private void OnDisable()
        {
            filled.Remove(this);
            bottle.selectEntered.RemoveListener(OnGrab);
            bottle.selectExited.RemoveListener(OnRelease);
            Untrack();
        }

        private void OnGrab(SelectEnterEventArgs args) => Track();
        private void OnRelease(SelectExitEventArgs args) => Untrack();

        private void Track()
        {
            if (!held.Contains(this)) held.Add(this);
        }

        private void Untrack()
        {
            held.Remove(this);
            immersedIn = null;
            canLift = false;
        }

        internal void CancelDip(Cauldron pot)
        {
            if (immersedIn != pot) return;
            immersedIn = null;
            canLift = false;
        }

        internal Cue SampleMouth(Cauldron pot)
        {
            if (IsFull || !bottle.isSelected) return Cue.None;

            var liquid = pot.Liquid;
            Vector3 lip = MouthPosition;
            float height = lip.y - liquid.SurfaceY;
            bool inside = liquid.InFootprint(lip, RimMargin);
            bool valid = cork.IsOpen && pot.CanFill(bottleKind);

            // The first valid underwater sample arms the scoop, including a
            // sideways entry. A sealed or premature dip needs a fresh entry.
            if (immersedIn == pot)
            {
                canLift &= valid;
                if (height >= SurfaceTolerance)
                {
                    bool fill = canLift && inside;
                    CancelDip(pot);
                    if (fill)
                    {
                        Fill(pot.CurrentRecipe, pot.ActiveColor);
                        return Cue.Filled;
                    }
                }
                else if (height < -liquid.Depth || !inside)
                    CancelDip(pot);
            }
            if (immersedIn == null && inside && height <= -SurfaceTolerance && height >= -liquid.Depth)
            {
                immersedIn = pot;
                canLift = valid;
            }

            if (!liquid.InFootprint(lip, 0.8f) || height > 1.1f)
                return Cue.None;
            if (!pot.CanFill(bottleKind)) return Cue.WrongKind;
            if (!cork.IsOpen) return Cue.Open;
            if (height < -liquid.Depth) return Cue.Retry;
            if (immersedIn == pot) return canLift ? Cue.Lift : Cue.Retry;
            return inside ? Cue.Lower : Cue.Center;
        }

        private void Fill(PotionRecipe recipe, Color color)
        {
            PotionPrefab = recipe.potionPrefab;
            PotionID = recipe.PotionID;
            FilledKind = recipe.Kind;
            if (recipe.TryGetShopPotionType(out var type))
            {
                if (!TryGetComponent<PotionItem>(out var item))
                    item = gameObject.AddComponent<PotionItem>();
                item.potionType = type;
                item.reward_per_potion = GameManager.GetOrderReward(recipe.Kind == PotionKind.Special);
            }
            LiquidColor = color;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", LiquidColor);
            contents.SetPropertyBlock(properties);
            contents.gameObject.SetActive(true);
            if (IsFull && isActiveAndEnabled) filled.Add(this);
        }
    }
}
