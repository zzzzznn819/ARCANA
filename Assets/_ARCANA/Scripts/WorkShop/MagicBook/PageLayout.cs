using UnityEngine;

namespace Arcana.Books
{
    // Print coordinates run from bottom left (0,0) to top right (960,1331).
    internal sealed partial class PageSurface
    {
        private void Picture(int slot, Texture2D art, float x, float y, float width, float height)
        {
            if (!art) return;
            float fit = Mathf.Min(width/art.width,height/art.height)*book.imageScale;
            float w = art.width*fit, h = art.height*fit;
            material.SetTexture("_Art"+slot, art);
            material.SetVector("_Box"+slot,new Vector4((x-w/2)/PrintWidth,(y-h/2)/PrintHeight,w/PrintWidth,h/PrintHeight));
        }

        private void Label(string s,float x,float y,float w,float size,bool center=true)
        {
            float h = size*1.75f;
            AddText(s,new Rect(center ? x-w/2 : x,y-h/2,w,h),Mathf.RoundToInt(size*book.textScale),
                center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
        }

        private void LayoutPage()
        {
            if (page == null) return;
            Label(page.title,480,1108,804,68);
            switch (page.layout)
            {
                case MagicBookPages.Layout.Contents:
                    Label(page.body,480,998,755,41);
                    for(int i=0;i<Mathf.Min(6,book.chapters.Length);i++)
                    {
                        float y=864-i*126;
                        Label(book.chapters[i],173,y,555,48,false);
                        Label(book.Chapter(i).ToString("00"),784,y,92,44);
                    }
                    Label("Touch the star to return",480,148,606,34);
                    break;
                case MagicBookPages.Layout.Grinding:
                case MagicBookPages.Layout.Cutting:
                    var steps=page.body.Split('\n');
                    for(int i=0;i<Mathf.Min(steps.Length,5);i++)
                    {
                        float y=939-175*i;
                        if (i<page.steps.Length) Picture(i,page.steps[i],196,y,200,164);
                        Label((i+1).ToString("00"),341,y,72,36);
                        AddText(steps[i],new Rect(406,y-76,453,152),Mathf.RoundToInt(45*book.textScale),TextAnchor.MiddleLeft);
                    }
                    break;
                case MagicBookPages.Layout.Garden:
                    for(int i=0;i<Mathf.Min(3,book.crops.Length);i++)
                    {
                        var crop=book.crops[i];
                        float y=897-i*302;
                        Picture(i,crop.picture,235,y,286,276);
                        Label(crop.name,398,y+94,455,48,false);
                        Label($"{crop.humidity.x} - {crop.humidity.y}% RH",466,y+24,390,43,false);
                        Label($"{crop.temperature.x} - {crop.temperature.y} °C",466,y-41,390,43,false);
                        Label($"{crop.seconds} seconds",466,y-106,390,43,false);
                    }
                    break;
                case MagicBookPages.Layout.Formula:
                    Formula();
                    break;
                default:
                    AddText(page.body,textArea,54,TextAnchor.UpperLeft);
                    break;
            }
        }

        private void Formula()
        {
            var recipe=page.recipe;
            material.SetFloat("_Silk",System.Array.IndexOf(recipe.ingredientIDs,"spider_web")==2 ? 1 : 0);
            bool known=book.Known(recipe);
            string kind=recipe.Kind==PotionKind.Normal ? "Standard" : "Special";
            Label(kind+(known ? "   /   Unlocked" : "   /   Locked"),480,1037,722,38);
            material.SetFloat("_Layout",known ? 5 : 6);
            float size=known ? 265 : 338;
            Picture(0,page.image,480,known ? 870 : 826,size,size);
            if (!known)
            {
                Label($"Unlock - {MagicBookPages.UnlockCost} Coins",534,477,440,44);
                Label(unlockFeedback ?? "Study this page to reveal",480,301,752,41);
                Label(unlockFeedback == null ? "the ingredients and method." : "Earn coins by delivering potions.",480,243,740,41);
                return;
            }
            if (page.liquidMask)
            {
                material.SetTexture("_Mask",page.liquidMask);
                material.SetFloat("_Masked",1);
                material.SetColor("_Liquid",recipe.FinalColor(book));
            }
            Label("Ingredients",480,701,330,39);
            int count=recipe.ingredientIDs.Length;
            for(int i=0;i<Mathf.Min(count,3);i++)
            {
                var item=book.Material(recipe.ingredientIDs[i]);
                if(item==null) continue;
                float x=480+(i-(count-1)*.5f)*(count==2 ? 336 : 267);
                Picture(i+1,item.picture,x,592,195,142);
                Label(item.name,x,485,260,39);
                Label(item.Action,x,438,249,33);
            }
            Label("Method",480,376,270,39);
            var lines=page.body.Replace("{bottle}",recipe.bottle==PotionKind.Normal?"normal":"special")
                .Replace("{seconds}",StirSeconds.ToString("0.#")).Split('\n');
            float dy=232f/Mathf.Max(1,lines.Length);
            for(int i=0;i<lines.Length;i++)
                Label($"{i+1}.  {lines[i]}",127,355-dy*(i+.5f),729,Mathf.Min(41,dy*.85f),false);
        }
    }
}
