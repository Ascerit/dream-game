using System;
using Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamGame
{
    internal sealed class RegionMap : VisualElement
    {
        private static readonly Vector2[] Road =
        {
            new(.23f, .63f), new(.38f, .59f), new(.51f, .45f), new(.62f, .48f), new(.77f, .34f)
        };

        private readonly Button west;
        private readonly Button east;
        private float roadPosition;

        internal RegionMap(Action<SettlementId> select)
        {
            AddToClassList("campaign-map");
            generateVisualContent += Draw;

            var north = new Label("С ↑");
            north.AddToClassList("campaign-north");
            Add(north);
            west = AddSite(SettlementId.WhiteFord, Road[0], select);
            east = AddSite(SettlementId.AlderCourt, Road[Road.Length - 1], select);
        }

        internal static string NameOf(SettlementId id) => id == SettlementId.WhiteFord ? "Белый Брод" : "Ольховый Двор";

        internal Button ButtonFor(SettlementId id) => id == SettlementId.WhiteFord ? west : east;

        internal void Show(SettlementId location, SettlementId selected, bool travelling)
        {
            ShowSite(west, SettlementId.WhiteFord, location, selected, travelling);
            ShowSite(east, SettlementId.AlderCourt, location, selected, travelling);
        }

        internal void SetPosition(float position)
        {
            roadPosition = position;
            MarkDirtyRepaint();
        }

        private Button AddSite(SettlementId site, Vector2 position, Action<SettlementId> select)
        {
            var button = new Button(() => select(site)) { name = $"settlement-{site}" };
            button.AddToClassList("campaign-site");
            button.style.left = Length.Percent(position.x * 100);
            button.style.top = Length.Percent(position.y * 100);
            Add(button);
            return button;
        }

        private static void ShowSite(Button button, SettlementId site, SettlementId location, SettlementId selected, bool travelling)
        {
            button.text = NameOf(site);
            button.EnableInClassList("campaign-site-current", site == location && !travelling);
            button.EnableInClassList("campaign-site-selected", site == selected);
            button.SetEnabled(!travelling);
        }

        private void Draw(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            Vector2 size = contentRect.size;
            if (size.x < 1 || size.y < 1) return;

            Fill(pen, size, new Color32(52, 70, 56, 255), new(0, .07f), new(.26f, .12f),
                new(.41f, .35f), new(.38f, .44f), new(.17f, .42f), new(0, .57f));
            Fill(pen, size, new Color32(54, 72, 56, 255), new(.64f, .66f), new(.84f, .55f), new(1, .61f),
                new(1, 1), new(.57f, 1), new(.52f, .86f));
            Fill(pen, size, new Color32(76, 80, 55, 255), new(.63f, 0), new(.92f, 0),
                new(1, .17f), new(.72f, .19f), new(.64f, .3f));
            Fill(pen, size, new Color32(65, 75, 52, 255), new(0, .81f), new(.19f, .79f),
                new(.46f, .9f), new(.44f, 1), new(0, 1));

            var river = new Vector2[] { new(.43f, 0), new(.47f, .19f), new(.46f, .29f),
                new(.51f, .45f), new(.55f, .62f), new(.48f, .81f), new(.51f, 1) };
            Stroke(pen, size, new Color32(33, 54, 53, 255), 20, river);
            Stroke(pen, size, new Color32(76, 116, 113, 255), 12, river);
            Stroke(pen, size, new Color32(40, 35, 25, 255), 8, Road);
            Stroke(pen, size, new Color32(204, 170, 104, 255), 4, Road);

            float path = Mathf.Clamp01(roadPosition) * (Road.Length - 1);
            int segment = Mathf.Min(Mathf.FloorToInt(path), Road.Length - 2);
            Vector2 marker = Vector2.Scale(Vector2.Lerp(Road[segment], Road[segment + 1], path - segment), size);
            pen.fillColor = new Color32(250, 230, 177, 255);
            pen.BeginPath();
            pen.Arc(marker, 7, 0, 360);
            pen.ClosePath();
            pen.Fill();
        }

        private static void Fill(Painter2D pen, Vector2 size, Color color, params Vector2[] points)
        {
            Trace(pen, size, points);
            pen.ClosePath();
            pen.fillColor = color;
            pen.Fill();
        }

        private static void Stroke(Painter2D pen, Vector2 size, Color color, float width, Vector2[] points)
        {
            Trace(pen, size, points);
            pen.strokeColor = color;
            pen.lineWidth = width;
            pen.lineJoin = LineJoin.Round;
            pen.Stroke();
        }

        private static void Trace(Painter2D pen, Vector2 size, Vector2[] points)
        {
            pen.BeginPath();
            pen.MoveTo(Vector2.Scale(points[0], size));
            for (int i = 1; i < points.Length; i++) pen.LineTo(Vector2.Scale(points[i], size));
        }
    }
}
