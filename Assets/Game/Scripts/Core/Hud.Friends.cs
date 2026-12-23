using UnityEngine;

namespace Roguelike
{
    /// <summary>Friends on the HUD: a name and how they're doing over each, an arrow to whoever's out of sight, and who's come and gone.</summary>
    public partial class Hud
    {
        const float NewsSeconds = 4f, EdgeIn = 74f;
        GUIStyle friendStyle;

        void DrawFriends(float w)
        {
            var coop = Coop.Current;
            var cam = Camera.main;
            if (coop == null || cam == null || Event.current.type != EventType.Repaint) return;
            friendStyle ??= new GUIStyle(markerStyle) { alignment = TextAnchor.MiddleCenter };
            foreach (var f in coop.Friends)
                if (f != null && f.Here) DrawFriend(cam, w, f, coop.Config.nameWithin);

            float age = Time.unscaledTime - coop.NewsAt;
            if (coop.News == null || age > NewsSeconds || coop.Players < 2 && !coop.Hosting) return;
            var size = friendStyle.CalcSize(new GUIContent(coop.News));
            var box = new Rect((w - size.x) * 0.5f - 36f, 128f, size.x + 72f, 46f);
            float alpha = Mathf.Clamp01((NewsSeconds - age) * 2f);
            Pointed(box, Faded(look.panelBottom, 0.72f * alpha));
            Write(box, coop.News, friendStyle, Faded(look.cream, alpha));
        }

        void DrawFriend(Camera cam, float w, FriendView f, float nameWithin)
        {
            float far = Vector3.Distance(player.transform.position, f.transform.position);
            Vector3 v = cam.WorldToViewportPoint(f.Over);
            var p = f.Pose;
            bool down = p.Is(Net.PoseFlags.Dead);
            string name = f.Who.Look.name + (down ? " is down" : p.Is(Net.PoseFlags.Busy) ? "  ..." : "");
            if (v.z > 0f && v.x is > 0f and < 1f && v.y is > 0f and < 1f)
            {
                float x = v.x * w, y = (1f - v.y) * ReferenceHeight;
                if (far <= nameWithin)
                {
                    WriteOutlined(new Rect(x - 200f, y - 40f, 400f, 32f), name, friendStyle, f.Colour);
                    if (!down && p.health < 0.995f) Bar(new Rect(x - 45f, y - 6f, 90f, 8f), p.health, f.Colour);
                    return;
                }
                WriteOutlined(new Rect(x - 200f, y - 40f, 400f, 32f), $"{name}  {Mathf.RoundToInt(far)} m", friendStyle, f.Colour);
                Diamond(x, y, 22f, look.goldDark);
                Diamond(x, y, 14f, f.Colour);
                return;
            }
            // Out of sight: on the edge of the screen, the way you'd turn.
            Vector3 to = cam.transform.InverseTransformPoint(f.Over);
            var way = new Vector2(to.x, -to.y);
            if (to.z < 0f) way.y = Mathf.Abs(way.y) + 0.35f * Mathf.Abs(to.z);   // behind you is down
            if (way.sqrMagnitude < 1e-4f) way = Vector2.up;
            way.Normalize();
            Vector2 middle = new(w * 0.5f, ReferenceHeight * 0.5f), room = middle - new Vector2(EdgeIn, EdgeIn);
            Vector2 at = middle + way * Mathf.Min(room.x / Mathf.Max(1e-3f, Mathf.Abs(way.x)), room.y / Mathf.Max(1e-3f, Mathf.Abs(way.y)));
            Diamond(at.x, at.y, 30f, look.goldDark);
            Diamond(at.x, at.y, 20f, f.Colour);
            WriteOutlined(new Rect(at.x - 100f, at.y - 48f, 200f, 28f), down ? "Down!" : $"{Mathf.RoundToInt(far)} m", friendStyle, look.cream);
        }
    }
}
