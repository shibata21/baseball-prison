using UnityEngine;

// Look only: swings the arms and legs of an NPC while it moves and folds them when it sits.
// It reads what Npc already does (root movement, Visual lowered when sitting) and never
// changes gameplay state.
public class NpcLimbs : MonoBehaviour
{
    public Transform rig;
    public Transform armL, armR, forearmL, forearmR;
    public Transform legL, legR, shinL, shinR;

    // Npc lowers the Visual by this much when sitting.
    const float SitDrop = 0.6f;
    // Extra drop so the hips reach the ground (sitting with knees up).
    const float ExtraDrop = 0.2f;

    Vector3 lastPos;
    float phase, amp;

    void Start()
    {
        lastPos = transform.parent != null ? transform.parent.position : transform.position;
    }

    void LateUpdate()
    {
        Vector3 p = transform.parent != null ? transform.parent.position : transform.position;
        Vector3 d = p - lastPos;
        d.y = 0f;
        lastPos = p;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float speed = d.magnitude / dt;

        float targetAmp = Mathf.Clamp01(speed / 1.2f);
        amp = Mathf.MoveTowards(amp, targetAmp, dt * 5f);
        phase += dt * (3.5f + speed * 2.2f) * (amp > 0.01f ? 1f : 0f);
        float run = Mathf.Clamp01((speed - 2f) / 3f);
        float sit = Mathf.Clamp01(-transform.localPosition.y / SitDrop);
        ApplyPose(sit, phase, amp, run);
    }

    public void ApplyPose(float sit, float ph, float a, float run)
    {
        float stand = 1f - sit;
        float s = Mathf.Sin(ph);
        float legSwing = Mathf.Lerp(26f, 42f, run) * a * stand;
        float armSwing = Mathf.Lerp(20f, 48f, run) * a * stand;
        float elbow = Mathf.Lerp(8f, 70f, run * a);

        if (rig != null) rig.localPosition = new Vector3(0f, -ExtraDrop * sit, 0f);

        SetX(legL, -145f * sit + s * legSwing);
        SetX(legR, -145f * sit - s * legSwing);
        SetX(shinL, 123f * sit + Mathf.Max(0f, -Mathf.Cos(ph)) * legSwing * 1.3f);
        SetX(shinR, 123f * sit + Mathf.Max(0f, Mathf.Cos(ph)) * legSwing * 1.3f);

        SetArm(armL, -20f * sit - s * armSwing, -5f);
        SetArm(armR, -20f * sit + s * armSwing, 5f);
        SetX(forearmL, -Mathf.Lerp(elbow, 89f, sit));
        SetX(forearmR, -Mathf.Lerp(elbow, 89f, sit));
    }

    static void SetX(Transform t, float deg)
    {
        if (t != null) t.localRotation = Quaternion.Euler(deg, 0f, 0f);
    }

    static void SetArm(Transform t, float deg, float roll)
    {
        if (t != null) t.localRotation = Quaternion.Euler(deg, 0f, roll);
    }
}
