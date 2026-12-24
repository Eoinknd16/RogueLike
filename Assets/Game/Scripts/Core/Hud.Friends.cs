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

            DrawDown(w, coop);
            float age = Time.unscaledTime - coop.NewsAt;
            if (coop.News == null || age > NewsSeconds || coop.Players < 2 && !coop.Hosting) return;
            var size = friendStyle.CalcSize(new GUIContent(coop.News));
            var box = new Rect((w - size.x) * 0.5f - 36f, 128f, size.x + 72f, 46f);
            float alpha = Mathf.Clamp01((NewsSeconds - age) * 2f);
            Pointed(box, Faded(look.panelBottom, 0.72f * alpha));
            Write(box, coop.News, friendStyle, Faded(look.cream, alpha));
        }

        // On the ground, with somebody on the way or not.
        void DrawDown(float w, Coop coop)
        {
            if (coop.Down is not { } d) return;
            float middle = w * 0.5f, y = ReferenceHeight * 0.76f;
            Pointed(new Rect(middle - 300f, y - 12f, 600f, 128f), Faded(look.panelBottom, 0.8f));
            string who = coop.Helper != null ? $"{coop.Helper.Who.Look.name} is getting you up" : "You're down. A friend can still get you up";
            Write(new Rect(middle - 500f, y, 1000f, 40f), who, friendStyle, look.cream);
            var bar = new Rect(middle - 170f, y + 46f, 340f, 14f);
            if (coop.Helper != null || d.Helped > 0.01f) Bar(bar, d.Helped, look.gold);
            else Bar(bar, d.Left01, new Color(0.9f, 0.2f, 0.22f));
            Write(new Rect(middle - 500f, y + 70f, 1000f, 34f), d.Giving > 0.02f ? $"Giving up  {Mathf.RoundToInt(d.Giving * 100f)}%" : $"{Mathf.CeilToInt(d.Left)}      Hold {Buttons.Name(Act.Interact)} to give up", friendStyle, Faded(look.cream, 0.85f));
        }

        // Somewhere out of sight: on the edge of the screen, the way you'd turn.
        void Beyond(Camera cam, float w, Vector3 goal, string text, Color colour)
        {
            Vector3 to = cam.transform.InverseTransformPoint(goal);
            var way = new Vector2(to.x, -to.y);
            if (to.z < 0f) way.y = Mathf.Abs(way.y) + 0.35f * Mathf.Abs(to.z);   // behind you is down
            if (way.sqrMagnitude < 1e-4f) way = Vector2.up;
            way.Normalize();
            Vector2 middle = new(w * 0.5f, ReferenceHeight * 0.5f), room = middle - new Vector2(EdgeIn, EdgeIn);
            Vector2 at = middle + way * Mathf.Min(room.x / Mathf.Max(1e-3f, Mathf.Abs(way.x)), room.y / Mathf.Max(1e-3f, Mathf.Abs(way.y)));
            Diamond(at.x, at.y, 30f, look.goldDark);
            Diamond(at.x, at.y, 20f, colour);
            WriteOutlined(new Rect(at.x - 100f, at.y - 48f, 200f, 28f), text, friendStyle, look.cream);
        }

        void DrawFriend(Camera cam, float w, FriendView f, float nameWithin)
        {
            float far = Vector3.Distance(player.transform.position, f.transform.position);
            Vector3 v = cam.WorldToViewportPoint(f.Over);
            var p = f.Pose;
            bool down = p.Is(Net.PoseFlags.Dead), savable = p.Is(Net.PoseFlags.Down);
            string name = f.Who.Look.name + (savable ? $" is down   {Mathf.CeilToInt(p.charge * Coop.Current.Config.downSeconds)}" : down ? " is dead" : p.Is(Net.PoseFlags.Busy) ? "  ..." : "");
            if (v.z > 0f && v.x is > 0f and < 1f && v.y is > 0f and < 1f)
            {
                float x = v.x * w, y = (1f - v.y) * ReferenceHeight;
                if (far <= nameWithin)
                {
                    WriteOutlined(new Rect(x - 200f, y - 40f, 400f, 32f), name, friendStyle, f.Colour);
                    if (savable || !down && p.health < 0.995f) Bar(new Rect(x - 45f, y - 6f, 90f, 8f), p.health, savable ? look.cream : f.Colour);
                    return;
                }
                WriteOutlined(new Rect(x - 200f, y - 40f, 400f, 32f), $"{name}  {Mathf.RoundToInt(far)} m", friendStyle, f.Colour);
                Diamond(x, y, 22f, look.goldDark);
                Diamond(x, y, 14f, f.Colour);
                return;
            }
            Beyond(cam, w, f.Over, savable ? $"Down!  {Mathf.RoundToInt(far)} m" : $"{Mathf.RoundToInt(far)} m", f.Colour);
        }
    }
}
