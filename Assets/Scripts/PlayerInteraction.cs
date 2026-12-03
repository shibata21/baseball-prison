using UnityEngine;
using UnityEngine.InputSystem;

// Walk up to an NPC: a ▼ appears over their head. Click to talk; each click shows the next line,
// and the click after the last line closes the talk. Benches work the same way (▼ + click to sit).
// Talking to a senior a second time, or sitting on a bench, hands over to a GameDirector cutscene.
public class PlayerInteraction : MonoBehaviour
{
    public Camera cam;
    public bool interactionEnabled = true;
    public float reach = 2.8f;

    Npc focus, talking;
    string[] talk;
    int lineIndex;
    bool resumeWander;
    Npc[] npcs;

    [System.NonSerialized] public GameDirector director;
    Collider[] seats;
    Collider seatFocus;
    Vector3 seatPoint;
    int seniorTalks;

    public bool IsTalking => talking != null;

    public void CloseAndDisable()
    {
        EndTalk();
        interactionEnabled = false;
        focus = null;
        seatFocus = null;
    }

    // Nearest bench seat the player is standing at and facing.
    void FindSeat()
    {
        seatFocus = null;
        if (seats == null)
        {
            var list = new System.Collections.Generic.List<Collider>();
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if (c.name == "Seat" && c.transform.parent != null && c.transform.parent.name.StartsWith("Bench")) list.Add(c);
            seats = list.ToArray();
        }
        Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
        float best = 1.7f;
        foreach (var c in seats)
        {
            if (c == null) continue;
            Vector3 p = c.ClosestPoint(transform.position + Vector3.up * 0.45f);
            Vector3 d = p - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > best) continue;
            if (dist > 0.3f && Vector3.Dot(d / dist, fwd) < 0.3f) continue;
            best = dist;
            seatFocus = c;
            seatPoint = p;
        }
    }

    void EndTalk()
    {
        if (talking != null && resumeWander) talking.wander = true;
        talking = null;
        talk = null;
    }

    static bool ClickPressed()
    {
        var m = Mouse.current;
        // The first click only locks the cursor (FirstPersonController), so it never starts a talk.
        return m != null && Cursor.lockState == CursorLockMode.Locked && m.leftButton.wasPressedThisFrame;
    }

    // Nearest NPC within reach that is roughly in front of the camera.
    Npc FindFocus()
    {
        if (npcs == null) npcs = FindObjectsByType<Npc>(FindObjectsSortMode.None);
        Npc best = null;
        float bestDist = reach;
        Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
        foreach (var n in npcs)
        {
            if (n == null) continue;
            Vector3 d = n.transform.position - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > bestDist) continue;
            if (dist > 0.3f && Vector3.Dot(d / dist, fwd) < 0.45f) continue;
            best = n;
            bestDist = dist;
        }
        return best;
    }

    void Update()
    {
        if (!interactionEnabled) return;
        bool click = ClickPressed();

        if (talking != null)
        {
            if ((talking.transform.position - transform.position).sqrMagnitude > reach * reach * 3f) { EndTalk(); return; }
            talking.FaceTowards(transform.position);
            if (click)
            {
                lineIndex++;
                if (lineIndex >= talk.Length) EndTalk();
            }
            return;
        }

        focus = FindFocus();
        if (focus == null) FindSeat(); else seatFocus = null;
        if (seatFocus != null && click && director != null)
        {
            director.SitOnBench(seatFocus.transform.parent, seatPoint);
            return;
        }
        if (focus != null && click && focus.isSenpai && director != null && ++seniorTalks >= 2)
        {
            director.SeniorBeating(focus);
            return;
        }
        if (focus != null && click)
        {
            talking = focus;
            talk = focus.NextTalk();
            lineIndex = 0;
            resumeWander = focus.wander;
            focus.wander = false;
            focus.FaceTowards(transform.position);
        }
    }

    void OnGUI()
    {
        if (!interactionEnabled) return;
        if (GameMenu.I != null && GameMenu.I.Blocking) return;
        float w = Screen.width, h = Screen.height;

        float c = Mathf.Max(3f, h / 180f);
        GameText.Fill(new Rect(w / 2 - c / 2, h / 2 - c / 2, c, c), new Color(1f, 1f, 1f, 0.8f));

        if (talking != null)
        {
            var box = new Rect(w * 0.1f, h * 0.68f, w * 0.8f, h * 0.25f);
            GameText.Fill(box, new Color(0f, 0f, 0f, 0.78f));
            GameText.Shadowed(new Rect(box.x + h * 0.03f, box.y + h * 0.015f, box.width, h * 0.05f), talking.displayName,
                GameText.Style(0.032f, talking.isSenpai ? new Color(1f, 0.55f, 0.45f) : new Color(0.7f, 0.85f, 1f), TextAnchor.UpperLeft, true));
            GameText.Wrapped(new Rect(box.x + h * 0.03f, box.y + h * 0.07f, box.width - h * 0.06f, box.height - h * 0.11f), talk[lineIndex],
                GameText.Style(0.038f, Color.white, TextAnchor.UpperLeft));
            string hint = lineIndex < talk.Length - 1 ? $"クリックで次へ　{lineIndex + 1}/{talk.Length}" : "クリックで閉じる";
            GameText.Shadowed(new Rect(box.x, box.yMax - h * 0.05f, box.width - h * 0.02f, h * 0.045f), hint,
                GameText.Style(0.024f, new Color(1f, 1f, 1f, 0.7f), TextAnchor.LowerRight));
        }
        else if (focus != null && focus.head != null && cam != null)
        {
            // Bobbing ▼ over the NPC's head.
            Vector3 sp = cam.WorldToScreenPoint(focus.head.position + Vector3.up * (0.28f +Mathf.Sin(Time.time * 5f) * 0.04f));
            if (sp.z > 0f)
            {
                float s = h * 0.06f;
                var r = new Rect(sp.x - s, h - sp.y - s, s * 2f, s);
                GameText.Shadowed(r, "▼", GameText.Style(0.05f, new Color(1f, 0.88f, 0.35f), TextAnchor.LowerCenter, true));
            }
        }
        else if (seatFocus != null && cam != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(seatPoint + Vector3.up * (0.45f + Mathf.Sin(Time.time * 5f) * 0.04f));
            if (sp.z > 0f)
            {
                float s = h * 0.06f;
                GameText.Shadowed(new Rect(sp.x - s, h - sp.y - s, s * 2f, s), "▼",
                    GameText.Style(0.05f, new Color(1f, 0.88f, 0.35f), TextAnchor.LowerCenter, true));
                GameText.Shadowed(new Rect(sp.x - h * 0.2f, h - sp.y, h * 0.4f, h * 0.045f), "クリックで座る",
                    GameText.Style(0.026f, Color.white, TextAnchor.UpperCenter, true));
            }
        }
    }
}
