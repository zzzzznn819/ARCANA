using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arcana.Books
{
    [CreateAssetMenu(menuName = "ARCANA/Magic Book Pages", fileName = "MagicBookPages")]
    public sealed class MagicBookPages : ScriptableObject
    {
        public enum Layout { Notes, Contents, Grinding, Cutting, Garden, Formula }
        [Serializable] public class MaterialInfo
        {
            public string name, id, storageId;
            public Texture2D picture;
            public Color tint;
            public ProcessingMethod method;
            public string Action => method == ProcessingMethod.Grinding ? "Grind" :
                method == ProcessingMethod.Cutting ? "Slice" : "Add whole";
        }

        [Serializable] public class Crop
        {
            public string name;
            public Texture2D picture;
            public Vector2Int humidity, temperature;
            public int seconds;
        }

        [Serializable] public class Page
        {
            public string title;
            public Layout layout;
            [TextArea(3, 10),Tooltip("配方頁每行一步，可用 {bottle}、{seconds}。")]
            public string body;
            [Tooltip("插圖。自訂完整成品圖時請清空液體遮罩。")]
            public Texture2D image;
            public Texture2D liquidMask;
            public Texture2D[] steps;
            public PotionRecipe recipe;
            public bool IsRecipe => layout == Layout.Formula && recipe != null;
        }

        public List<Page> pages = new();
        public List<MaterialInfo> materials = new();
        public Crop[] crops;
        public string[] chapters;
        public Font font;
        [Range(.8f,1.2f)] public float textScale = 1;
        [Range(.7f,1.1f)] public float imageScale = 1;
        public Color buttonColor = new Color(.29f,.13f,.22f);
        public Color gold = new Color(1f,.8f,.35f);
        public AudioClip pageTurn;
        [Range(0,1)] public float pageTurnVolume = .68f;
        public AudioClip chime;
        [Range(0,1)] public float volume = .65f;
        [Range(.3f,2)] public float sparkleSeconds = 1.1f;
        [Tooltip("Initial units per empty slot in ProcessingTest. Set to zero to disable.")]
        [Min(0)] public int testStock;
        public MaterialInfo Material(string id) => materials.Find(m=>m.id==id);
        public MaterialInfo Stored(string id) => materials.Find(m=>m.storageId==id);
        public Page At(int number) => number>0 && number<=pages.Count ? pages[number-1] : null;

        public int Chapter(int chapter)
        {
            return 1 + pages.FindIndex(p => chapter < 3
                ? p.layout == (Layout)((int)Layout.Grinding + chapter)
                : p.IsRecipe && (chapter == 3 ? p.recipe.Kind == PotionKind.Normal :
                  p.recipe.Kind == PotionKind.Special && Array.IndexOf(p.recipe.ingredientIDs, chapter == 4 ? "lizard_tail" : "spider_web") >= 0));
        }

        public const int UnlockCost = 15;
        private const string Prefix = "ARCANA.Book.Recipes.v1.";
        internal bool IsTestCopy { get; private set; }
        private static readonly HashSet<string> processingUnlocks = new();

#if UNITY_EDITOR
        // Runs for every Play, even when the editor skips domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BeginPlaySession() => processingUnlocks.Clear();

        // Only this scene's book and cauldron use the temporary unlocks.
        internal MagicBookPages ForProcessingTest()
        {
            var copy = Instantiate(this);
            copy.IsTestCopy = true;
            return copy;
        }
#endif

        public bool Known(PotionRecipe recipe) => recipe.unlockedByDefault ||
            (IsTestCopy ? processingUnlocks.Contains(recipe.PotionID)
                        : PlayerPrefs.GetInt(Prefix + recipe.PotionID, 0) == 1);
        public event Action Changed;
        public bool Unlock(Page page)
        {
            if (page == null || !page.IsRecipe || Known(page.recipe) || !pages.Contains(page)) return false;
            if (GameManager.Instance == null || !GameManager.Instance.SpendCoins(UnlockCost)) return false;
            if (IsTestCopy)
                processingUnlocks.Add(page.recipe.PotionID);
            else
            {
                PlayerPrefs.SetInt(Prefix + page.recipe.PotionID, 1);
                PlayerPrefs.Save();
            }
            Changed?.Invoke();
            return true;
        }

        [ContextMenu("重置圖鑑配方解鎖進度")]
        public void ResetDiscoveries()
        {
            if (IsTestCopy)
                processingUnlocks.Clear();
            else
            {
                foreach (var page in pages)
                    if (page.IsRecipe) PlayerPrefs.DeleteKey(Prefix + page.recipe.PotionID);
                PlayerPrefs.Save();
            }
            Changed?.Invoke();
        }
    }
}
