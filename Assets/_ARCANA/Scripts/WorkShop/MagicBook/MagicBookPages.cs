using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arcana.Books
{
    [CreateAssetMenu(menuName = "ARCANA/Magic Book Pages", fileName = "MagicBookPages")]
    public sealed class MagicBookPages : ScriptableObject
    {
        [Serializable]
        public class Page
        {
            [Tooltip("選填。標題會顯示在頁面上方。")]
            public string title;
            [TextArea(4, 16), Tooltip("可分行。較長的內容建議分頁，方便在 VR 閱讀。")]
            public string body;
            [Tooltip("可直接拖入 PNG 或 JPG。圖片依原比例顯示，可搭配文字。")]
            public Texture2D image;
        }

        [Header("第 1 頁在右側，翻頁後左 2、右 3，以此類推")]
        public List<Page> pages = new List<Page> { new Page() };

        [Tooltip("可指定支援所需語言的動態字型。留空會嘗試使用裝置上的中文字型。")]
        public Font font;
    }
}
