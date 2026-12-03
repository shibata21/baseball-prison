using System.Collections;
using UnityEngine;

public class Npc : MonoBehaviour
{
    public string displayName = "1年";
    public string[] lines = { "……" };
    public bool isSenpai;
    public Transform head;
    public Transform visual;
    public bool wander;

    int talkIndex;
    bool sitting;
    float bob;
    Vector3 home, wanderTarget;
    float wanderWait;

    public bool Moving { get; private set; }

    void Start()
    {
        home = transform.position;
        wanderTarget = home;
        wanderWait = Random.Range(0f, 4f);
    }

    // Multi-line talks set at runtime by NpcDialogue; falls back to the single scene lines.
    [System.NonSerialized] public string[][] talks;
    int talkSet;

    public string[] NextTalk()
    {
        if (talks == null || talks.Length == 0) return new[] { NextLine() };
        var t = talks[talkSet % talks.Length];
        talkSet++;
        return t;
    }

    public string NextLine()
    {
        if (lines == null || lines.Length == 0) return "……";
        string l = lines[talkIndex % lines.Length];
        talkIndex++;
        return l;
    }

    public void FaceTowards(Vector3 p)
    {
        Vector3 d = p - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
    }

    public void SetSitting(bool s) => sitting = s;

    public void StopWander()
    {
        wander = false;
        bob = 0f;
    }

    public IEnumerator RunTo(Vector3 pos, float speed)
    {
        Moving = true;
        while ((pos - transform.position).sqrMagnitude > 0.0025f)
        {
            FaceTowards(pos);
            transform.position = Vector3.MoveTowards(transform.position, pos, speed * Time.deltaTime);
            bob += Time.deltaTime * speed * 3f;
            yield return null;
        }
        transform.position = pos;
        bob = 0f;
        Moving = false;
    }

    void Update()
    {
        if (wander && !Moving)
        {
            wanderWait -= Time.deltaTime;
            if (wanderWait <= 0f)
            {
                Vector2 r = Random.insideUnitCircle * 3f;
                wanderTarget = home + new Vector3(r.x, 0f, r.y);
                wanderWait = Random.Range(3f, 7f);
            }
            if ((wanderTarget - transform.position).sqrMagnitude > 0.04f)
            {
                FaceTowards(wanderTarget);
                transform.position = Vector3.MoveTowards(transform.position, wanderTarget, 1.1f * Time.deltaTime);
                bob += Time.deltaTime * 5f;
            }
        }

        if (visual != null)
        {
            float target = sitting ? -0.6f : Mathf.Abs(Mathf.Sin(bob)) * 0.06f;
            Vector3 lp = visual.localPosition;
            lp.y = sitting ? Mathf.MoveTowards(lp.y, target, Time.deltaTime * 2f) : target;
            visual.localPosition = lp;
        }
    }
}
