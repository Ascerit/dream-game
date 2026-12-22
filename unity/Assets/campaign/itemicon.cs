using Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamGame
{
    /// <summary>Small illustrated inventory plate, drawn in a 100 × 100 view box.</summary>
    internal sealed class ItemIcon : VisualElement
    {
        private static readonly Color Brass = new Color32(224, 178, 98, 255);
        private static readonly Color Leather = new Color32(160, 92, 54, 255);
        private static readonly Color Shade = new Color32(82, 52, 36, 255);
        private static readonly Color Paper = new Color32(232, 209, 157, 255);
        private static readonly Color Steel = new Color32(177, 193, 184, 255);
        private static readonly Color Edge = new Color32(93, 115, 113, 255);
        private readonly ItemId id;

        internal ItemIcon(ItemId id)
        {
            this.id = id;
            pickingMode = PickingMode.Ignore;
            AddToClassList("item-icon");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            float size = Mathf.Min(contentRect.width, contentRect.height);
            if (size < 1) return;
            Vector2 origin = contentRect.center - Vector2.one * (size * .5f);
            Vector2 Point(float x, float y) => origin + new Vector2(x, y) * (size / 100);
            void Shape(Color color, params int[] xy)
            {
                pen.BeginPath();
                pen.MoveTo(Point(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) pen.LineTo(Point(xy[i], xy[i + 1]));
                pen.ClosePath();
                pen.fillColor = color;
                pen.Fill();
            }

            switch (id)
            {
                case ItemId.Knife:
                    Shape(Leather, 13,78, 38,53, 46,61, 21,86);
                    Shape(Brass, 11,78, 16,73, 26,83, 21,88);
                    Shape(Steel, 38,51, 79,10, 78,26, 72,38, 51,62);
                    Shape(Edge, 44,56, 78,19, 72,38, 51,62);
                    Shape(Brass, 29,47, 34,42, 59,67, 54,72);
                    break;
                case ItemId.Hammer:
                    Shape(Leather, 14,79, 58,27, 67,35, 23,87);
                    Shape(Shade, 20,84, 64,32, 67,35, 23,87);
                    Shape(Brass, 14,79, 18,74, 27,82, 23,87);
                    Shape(Steel, 29,22, 43,7, 75,35, 88,42, 72,60, 63,47);
                    Shape(Edge, 29,22, 34,16, 69,42, 72,60, 63,47);
                    Shape(Paper, 70,57, 86,40, 90,44, 74,62);
                    break;
                case ItemId.Scales:
                    Shape(Brass, 48,13, 52,13, 54,75, 46,75);
                    Shape(Brass, 11,28, 89,28, 89,32, 11,32);
                    Shape(Paper, 44,17, 50,10, 56,17, 50,24);
                    foreach (int x in new[] { 22, 78 })
                    {
                        Shape(Paper, x-1,31, x+1,31, x-14,57, x-16,57);
                        Shape(Paper, x-1,31, x+1,31, x+16,57, x+14,57);
                        Shape(Brass, x-18,55, x+18,55, x+10,65, x-10,65);
                    }
                    Shape(Leather, 31,78, 50,69, 69,78, 69,82, 31,82);
                    break;
                case ItemId.Shirt:
                case ItemId.Doublet:
                    bool coat = id == ItemId.Doublet;
                    Shape(coat ? Leather : Paper, 8,50, 22,22, 40,13, 50,21, 60,13, 78,22, 92,50,
                        77,58, 68,40, 72,83, 28,83, 32,40, 23,58);
                    Shape(coat ? Shade : Brass, 50,21, 60,13, 68,40, 72,83, 50,83);
                    Shape(Shade, 38,15, 50,21, 62,15, 50,34);
                    if (coat)
                    {
                        Shape(Brass, 30,58, 70,58, 70,65, 30,65);
                        for (int y = 33; y < 54; y += 9) Shape(Brass, 47,y, 53,y, 53,y+4, 47,y+4);
                    }
                    break;
                case ItemId.Boots:
                    foreach (int offset in new[] { 0, 29 })
                    {
                        int y = offset / 3;
                        Shape(Shade, 15+offset,18+y, 43+offset,18+y, 40+offset,55+y,
                            59+offset,64+y, 60+offset,75+y, 14+offset,75+y);
                        Shape(Leather, 18+offset,23+y, 40+offset,23+y, 36+offset,56+y,
                            58+offset,65+y, 58+offset,69+y, 17+offset,69+y);
                        Shape(Brass, 13+offset,17+y, 45+offset,17+y, 45+offset,24+y, 13+offset,24+y);
                    }
                    break;
                case ItemId.Pack:
                    Shape(Brass, 35,28, 40,10, 60,10, 65,28, 58,28, 56,16, 44,16, 42,28);
                    Shape(Shade, 16,37, 84,37, 84,81, 76,88, 24,88, 16,81);
                    Shape(Leather, 19,23, 81,23, 84,46, 50,60, 16,46);
                    Shape(Brass, 44,45, 56,45, 56,66, 44,66);
                    Shape(Shade, 47,49, 53,49, 53,58, 47,58);
                    break;
                case ItemId.Iron:
                    Shape(Edge, 9,55, 59,24, 84,35, 91,51, 41,81, 9,70);
                    Shape(Steel, 9,55, 59,24, 84,35, 35,65);
                    Shape(Paper, 34,63, 83,33, 85,36, 36,66);
                    Shape(new Color32(69, 88, 86, 255), 35,65, 84,35, 91,51, 41,81);
                    break;
                case ItemId.Letter:
                    Shape(Paper, 9,23, 91,23, 91,77, 9,77);
                    Shape(Leather, 9,23, 91,23, 50,57);
                    Shape(Brass, 9,23, 91,23, 50,51);
                    Shape(new Color32(156, 59, 39, 255), 40,46, 47,39, 57,41, 62,52, 54,61, 44,59);
                    Shape(Paper, 46,50, 50,45, 54,50, 50,55);
                    break;
            }
        }
    }
}
