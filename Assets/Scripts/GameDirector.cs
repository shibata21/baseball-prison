using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Event flow for the first day: free roam -> "1年！！" call -> line up -> rule talk -> voice drill -> end.
public class GameDirector : MonoBehaviour
{
    public enum Phase { FreeRoam, Gather, Explain, Drill, End, Cutscene, GameOver }

    public FirstPersonController player;
    public PlayerInteraction interaction;
    public List<Npc> freshmen = new List<Npc>();
    public List<Npc> senpais = new List<Npc>();

    public float freeRoamSeconds = 60f;
    public Vector3 formationOrigin = new Vector3(-34f, 0f, 4f); // front-left seat
    public float columnSpacing = 2.2f;
    public float rowSpacing = 1.8f;
    public int columns = 4;  // 4 classes
    public int rows = 3;
    public int playerSeat = 4;

    // Voice drill: each shouter runs to the right-field foul pole and shouts back at the group.
    public Vector3 polePosition = new Vector3(63.3f, 0f, 63.3f);
    public Vector3 shoutSpot = new Vector3(60.5f, 0f, 61.5f);
    public float shouterRunSpeed = 12f;
    public int judgeTurns = 2; // how many other first-years the player judges before their own turn

    // Senpai anger: rises when the player answers a quiet shout or misses on their own turn.
    // At max, the gut-punch cutscene plays and the game is over.
    public int angerMax = 4;
    public int meterLapLimit = 5; // own turn: this many laps of the needle without shouting angers the captain
    public float replySeconds = 0.65f; // other's turn: time to answer after a shout
    public int ignoreLimit = 4;   // other's turn: this many loud shouts left unanswered in total (hidden count) is an instant game over

    public Phase CurrentPhase { get; private set; }
    public bool Ended => CurrentPhase == Phase.End || CurrentPhase == Phase.GameOver;

    static readonly string[] Phrases = { "押忍！！", "おはようございます！！", "こんにちは！！", "こんばんは！！", "失礼します！！" };

    static readonly string[] RuleTalk =
    {
        "これから声出し練習を始める。",
        "一人ずつ、あそこのライトポールまで走れ。そこから叫ぶんだ。",
        "「押忍」「おはようございます」「こんにちは」「こんばんは」「失礼します」。この5つだ。",
        "ここまで聞こえたら、残りは全員で「押忍！！」と返せ。聞こえなかったら黙ってろ。",
        "5つ全部に返事が来たら一人終わり。来なけりゃ何回でもやり直しだ。",
        "聞こえてもねえのに返事したり、てめえの声が小さかったり……俺をナメた真似は覚えとくからな。始めろ。",
    };

    class Shout
    {
        public Transform anchor;
        public string speaker;
        public string text;
        public float loud;
        public float until;
    }

    readonly List<Shout> shouts = new List<Shout>();
    readonly List<Shout> voiceLog = new List<Shout>();

    float roamTimer;
    string bigCall; float bigCallUntil;
    string senpaiLine; float senpaiLineUntil;
    string dialogSpeaker, dialogLine;
    bool showTutorial;
    string replyCount; float replyCountUntil;
    string turnLabel;

    bool replyWindow; float replyWindowEnd, replyWindowLen;
    bool meterActive; float meterValue, meterCenter, meterWidth; string meterPhrase;
    int redoCount, judgeMistakes;

    int anger; float angerFlashUntil;
    int ignoredLoud;
    string gameOverReason = "先輩の怒りが限界を超えた。";
    string voiceText; float voiceSize, voiceStart; bool voiceStrong;
    const float VoiceDuration = 1.3f;

    // The player's own shout, shown big in the middle of the screen; size follows how well it went.
    void ShowPlayerVoice(string text, float size, bool strong)
    {
        voiceText = text;
        voiceSize = size;
        voiceStrong = strong;
        voiceStart = Time.time;
    }
    bool letterbox; float fade; string impactText; float impactUntil; float redFlashUntil;

    Vector3[] seats;
    Npc[] seatNpc;

    void Awake()
    {
        // Title screen and Esc menu; added here so the shared scene file stays untouched.
        var menu = gameObject.AddComponent<GameMenu>();
        menu.player = player;
        menu.director = this;
        interaction.director = this;
    }

    void Start()
    {
        CurrentPhase = Phase.FreeRoam;
        foreach (var n in freshmen) n.wander = true;
        NpcDialogue.Assign(freshmen, senpais);
        CreateFoulPole();
    }

    // Built at runtime so the shared scene file does not need to change. Borrows an existing
    // scene material and tints it yellow through a property block (no asset is modified).
    void CreateFoulPole()
    {
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "FoulPoleRight";
        pole.transform.position = polePosition + Vector3.up * 8f;
        pole.transform.localScale = new Vector3(0.35f, 8f, 0.35f);
        Destroy(pole.GetComponent<Collider>());
        var r = pole.GetComponent<Renderer>();
        var src = GameObject.Find("FenceRight");
        if (src != null && src.TryGetComponent<Renderer>(out var sr)) r.sharedMaterial = sr.sharedMaterial;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", new Color(0.95f, 0.8f, 0.15f));
        mpb.SetTexture("_BaseMap", Texture2D.whiteTexture);
        r.SetPropertyBlock(mpb);
    }

    static bool SpacePressed()
    {
        if (GameMenu.I != null && GameMenu.I.Blocking) return false;
        var kb = Keyboard.current;
        return kb != null && kb.spaceKey.wasPressedThisFrame;
    }

    // Answering on someone else's turn: Space or a left click.
    static bool ReplyPressed()
    {
        if (SpacePressed()) return true;
        if (GameMenu.I != null && GameMenu.I.Blocking) return false;
        var m = Mouse.current;
        return m != null && Cursor.lockState == CursorLockMode.Locked && m.leftButton.wasPressedThisFrame;
    }

    static bool AdvancePressed()
    {
        if (GameMenu.I != null && GameMenu.I.Blocking) return false;
        var kb = Keyboard.current;
        var m = Mouse.current;
        return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
               || (m != null && Cursor.lockState == CursorLockMode.Locked && m.leftButton.wasPressedThisFrame);
    }

    void Update()
    {
        shouts.RemoveAll(s => Time.time > s.until);
        if (GameMenu.I != null && GameMenu.I.Blocking) return; // title or Esc menu is up

        var kb = Keyboard.current;
        if (CurrentPhase == Phase.FreeRoam)
        {
            roamTimer += Time.deltaTime;
            // T skips the wait (for demos/testing).
            if (kb != null && kb.tKey.wasPressedThisFrame) roamTimer = freeRoamSeconds;
            if (roamTimer >= freeRoamSeconds && !interaction.IsTalking) StartCoroutine(GatherRoutine());
            else if (roamTimer >= freeRoamSeconds + 4f) StartCoroutine(GatherRoutine());
        }
        else if (CurrentPhase == Phase.End || CurrentPhase == Phase.GameOver)
        {
            // Result screens: the cursor is free so the button can be clicked.
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (kb != null && kb.rKey.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    void AddShout(Transform anchor, string speaker, string text, float loud, float duration, bool show = true)
    {
        var s = new Shout { anchor = anchor, speaker = speaker, text = text, loud = loud, until = Time.time + duration };
        GameAudio.Shout(anchor, speaker, text, loud);
        if (!show) return; // already shown as the senior's line at the top of the screen
        if (anchor != null) shouts.Add(s);
        voiceLog.Add(s);
        if (voiceLog.Count > 5) voiceLog.RemoveAt(0);
    }

    IEnumerator SenpaiSays(string line, float duration, float shake = 0.03f)
    {
        senpaiLine = line;
        senpaiLineUntil = Time.time + duration;
        AddShout(senpais[0].head, senpais[0].displayName, line, 1f, duration, false);
        player.shake = shake;
        yield return new WaitForSeconds(0.25f);
        player.shake = 0f;
        yield return new WaitForSeconds(Mathf.Max(0f, duration - 0.25f));
    }

    // Returns true when the meter hit max and the game-over cutscene has taken over.
    bool AddAnger()
    {
        anger = Mathf.Min(angerMax, anger + 1);
        angerFlashUntil = Time.time + 0.8f;
        GameAudio.Anger();
        if (anger < angerMax) return false;
        StopAllCoroutines(); // ends the drill; the cutscene below starts after this
        StartCoroutine(GutPunchRoutine());
        return true;
    }

    IEnumerator Fade(float to, float duration)
    {
        float from = fade;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            fade = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        fade = to;
    }

    IEnumerator GutPunchRoutine()
    {
        CurrentPhase = Phase.Cutscene;
        replyWindow = false;
        meterActive = false;
        turnLabel = null;
        replyCount = null;
        senpaiLine = null;
        player.canLook = false;
        player.shake = 0f;

        var cap = senpais[0];
        AddShout(cap.head, cap.displayName, "……おい。", 1f, 1.6f, false);
        senpaiLine = "……おい。";
        senpaiLineUntil = Time.time + 1.6f;
        yield return new WaitForSeconds(1.4f);

        // Cut: the captain is standing right in front of the player.
        yield return Fade(1f, 0.35f);
        letterbox = true;
        shouts.Clear();
        player.eyeHeight = 1.6f;
        player.SetPitch(0f);
        Vector3 fwd = Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward;
        Vector3 capPos = player.transform.position + fwd * 1.15f;
        capPos.y = cap.transform.position.y;
        cap.StopWander();
        cap.SetSitting(false);
        cap.transform.position = capPos;
        cap.FaceTowards(player.transform.position);
        yield return new WaitForSeconds(0.4f);
        yield return Fade(0f, 0.35f);

        yield return SenpaiSays("立て。", 1.3f, 0f);
        yield return SenpaiSays("てめえ、さっきから俺をナメてんのか？", 2.2f, 0f);

        // Wind-up, then the punch.
        Vector3 back = capPos - fwd * 0.35f;
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            cap.transform.position = Vector3.Lerp(capPos, back, t / 0.35f);
            yield return null;
        }
        yield return new WaitForSeconds(0.25f);
        Vector3 hit = capPos + fwd * 0.45f;
        for (float t = 0f; t < 0.08f; t += Time.deltaTime)
        {
            cap.transform.position = Vector3.Lerp(back, hit, t / 0.08f);
            yield return null;
        }
        impactText = "ドスッ";
        GameAudio.Impact(true);
        impactUntil = Time.time + 1.2f;
        redFlashUntil = Time.time + 0.35f;
        player.shake = 0.25f;
        yield return new WaitForSeconds(0.3f);
        player.shake = 0.05f;

        // Double over: the view sinks and drops to the ground.
        player.eyeHeight = 0.55f;
        float startPitch = 0f;
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            player.SetPitch(Mathf.Lerp(startPitch, 55f, Mathf.SmoothStep(0f, 1f, t / 1.2f)));
            yield return null;
        }
        player.shake = 0f;
        yield return new WaitForSeconds(0.6f);
        yield return SenpaiSays("……声出しもまともにできねえ奴が、野球なんかできると思うなよ。", 3f, 0f);
        yield return Fade(1f, 1.6f);
        yield return new WaitForSeconds(0.6f);
        letterbox = false;
        CurrentPhase = Phase.GameOver;
    }

    // Clearing the drill: back in the line, the leader walks up, mouths off and hits the player once anyway.
    IEnumerator ClearPunchRoutine()
    {
        CurrentPhase = Phase.Cutscene; // so the letterbox, fade and hit text are drawn
        replyCount = null;
        var s = senpais[0];
        Vector3 sPos = s.transform.position;
        Quaternion sRot = s.transform.rotation;
        yield return SenpaiSays("……チッ。", 1.4f, 0f);

        // Cut: the leader is standing in front of the seated player.
        yield return Fade(1f, 0.3f);
        letterbox = true;
        shouts.Clear();
        Vector3 fwd = Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward;
        Vector3 front = player.transform.position + fwd * 1.0f;
        front.y = sPos.y;
        s.StopWander();
        s.transform.position = front;
        s.FaceTowards(player.transform.position);
        player.canLook = false;
        player.SetPitch(-20f);
        yield return new WaitForSeconds(0.3f);
        yield return Fade(0f, 0.3f);

        yield return SenpaiSays("何回やり直してんだよ。お前一人のせいで、全員の朝が潰れたんだぞ。", 3f, 0f);
        yield return SenpaiSays("3年に詰められんのは俺らなんだよ。わかってんのか、あ？", 2.6f, 0f);

        // One hit.
        impactText = "ゴッ";
        impactUntil = Time.time + 0.7f;
        redFlashUntil = Time.time + 0.35f;
        GameAudio.Impact(true);
        player.shake = 0.3f;
        float yaw = player.Yaw;
        for (float t = 0f; t < 0.12f; t += Time.deltaTime)
        {
            player.SetYaw(yaw - Mathf.Lerp(0f, 35f, t / 0.12f));
            player.SetPitch(Mathf.Lerp(-20f, 25f, t / 0.12f));
            yield return null;
        }
        player.shake = 0.04f;
        player.eyeHeight = 0.6f;
        yield return new WaitForSeconds(1.0f);
        player.shake = 0f;

        yield return SenpaiSays("……明日も7時だ。遅れたら、こんなもんじゃ済まねえぞ。", 3f, 0f);
        yield return Fade(1f, 1.2f);
        yield return new WaitForSeconds(0.5f);
        letterbox = false;
        s.transform.position = sPos;
        s.transform.rotation = sRot;
    }

    // ---------- Free-roam events (cutscenes that hand control back; never a game over) ----------

    Npc NearestSenior(Vector3 p)
    {
        Npc best = senpais[0];
        foreach (var s in senpais)
            if ((s.transform.position - p).sqrMagnitude < (best.transform.position - p).sqrMagnitude) best = s;
        return best;
    }

    void BeginRoamEvent()
    {
        CurrentPhase = Phase.Cutscene;
        interaction.CloseAndDisable();
        player.canMove = false;
        player.canLook = false;
        player.shake = 0f;
        senpaiLine = null;
    }

    void EndRoamEvent()
    {
        letterbox = false;
        fade = 0f;
        impactText = null;
        player.shake = 0f;
        player.eyeHeight = 1.6f;
        player.SetPitch(0f);
        player.Controller.enabled = true;
        player.canMove = true;
        player.canLook = true;
        interaction.interactionEnabled = true;
        CurrentPhase = Phase.FreeRoam;
    }

    int benchSits, seniorBeatings;

    // The first time is a warning (control comes back); doing it again is a different assault and a game over.
    public void SitOnBench(Transform bench, Vector3 seatPoint)
    {
        if (CurrentPhase != Phase.FreeRoam) return;
        StartCoroutine(benchSits++ == 0 ? BenchSlapRoutine(bench, seatPoint) : BenchKickRoutine(bench, seatPoint));
    }

    public void SeniorBeating(Npc senior)
    {
        if (CurrentPhase != Phase.FreeRoam) return;
        StartCoroutine(seniorBeatings++ == 0 ? SeniorBeatingRoutine(senior) : SeniorHeadbuttRoutine(senior));
    }

    IEnumerator RoamGameOver(string reason)
    {
        gameOverReason = reason;
        yield return Fade(1f, 1.2f);
        yield return new WaitForSeconds(0.6f);
        letterbox = false;
        player.shake = 0f;
        CurrentPhase = Phase.GameOver;
    }

    IEnumerator Blows(string[] blows, float fadeStep, float fadeMax)
    {
        foreach (var b in blows)
        {
            impactText = b;
            impactUntil = Time.time + 0.3f;
            redFlashUntil = Time.time + 0.35f;
            GameAudio.Impact(b == "ドガッ" || b == "ドゴッ");
            player.shake = 0.3f;
            yield return new WaitForSeconds(0.15f);
            player.shake = 0.04f;
            fade = Mathf.Min(fadeMax, fade + fadeStep);
            yield return new WaitForSeconds(Random.Range(0.3f, 0.5f));
        }
        player.shake = 0f;
    }

    // Sitting on the bench again: kicked off it and stomped. Game over.
    IEnumerator BenchKickRoutine(Transform bench, Vector3 seatPoint)
    {
        BeginRoamEvent();
        var s = NearestSenior(seatPoint);
        Vector3 outward = bench.forward; outward.y = 0f; outward.Normalize();
        Vector3 side = bench.right; side.y = 0f; side.Normalize();
        float seatYaw = Quaternion.LookRotation(outward).eulerAngles.y;
        player.Controller.enabled = false;
        yield return Fade(1f, 0.25f);
        Vector3 seat = new Vector3(seatPoint.x, player.transform.position.y, seatPoint.z) + outward * 0.15f;
        player.transform.position = seat;
        player.SetYaw(seatYaw);
        player.SetPitch(0f);
        player.eyeHeight = 1.05f;
        yield return Fade(0f, 0.25f);
        yield return new WaitForSeconds(1.2f);

        senpaiLine = "……おい。";
        senpaiLineUntil = Time.time + 1.4f;
        yield return new WaitForSeconds(1.2f);

        yield return Fade(1f, 0.3f);
        letterbox = true;
        s.StopWander();
        s.transform.position = new Vector3(seatPoint.x, s.transform.position.y, seatPoint.z) + outward * 1.15f;
        s.FaceTowards(player.transform.position);
        player.SetPitch(-18f);
        yield return new WaitForSeconds(0.3f);
        yield return Fade(0f, 0.3f);

        yield return SenpaiSays("お前、さっき何て言われた？", 2f, 0f);
        yield return SenpaiSays("その耳が飾りなら、もういらねえよな。", 2.4f, 0f);

        // Kicked off the bench: the view is thrown sideways onto the ground.
        impactText = "ドゴッ";
        impactUntil = Time.time + 0.6f;
        redFlashUntil = Time.time + 0.35f;
        GameAudio.Impact(true);
        player.shake = 0.3f;
        player.eyeHeight = 0.25f;
        Vector3 landed = seat + side * 1.3f + outward * 0.4f;
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            float k = t / 0.2f;
            player.transform.position = Vector3.Lerp(seat, landed, k);
            player.SetYaw(seatYaw + Mathf.Lerp(0f, 75f, k));
            player.SetPitch(Mathf.Lerp(-18f, 30f, k));
            yield return null;
        }
        player.transform.position = landed;
        player.shake = 0.05f;
        yield return new WaitForSeconds(0.8f);

        yield return Blows(new[] { "ガッ", "ガッ", "ゴッ", "ガッ" }, 0.18f, 0.8f);
        yield return SenpaiSays("……こいつ、邪魔だ。端に寄せとけ。", 2.6f, 0f);
        yield return RoamGameOver("懲りずに、またベンチに座った。");
    }

    // Bothering a senior yet again: grabbed by the collar, headbutted, kicked on the ground. Game over.
    IEnumerator SeniorHeadbuttRoutine(Npc s)
    {
        BeginRoamEvent();
        letterbox = true;
        s.FaceTowards(player.transform.position);
        player.SetYaw(YawTowards(player.transform.position, s.transform.position));
        player.SetPitch(0f);
        player.Controller.enabled = false;

        yield return SenpaiSays("……お前、まだ来んのか。", 2f, 0f);
        yield return SenpaiSays("口で言ってわかんねえなら、体に覚えさせるしかねえよな。", 2.8f, 0f);

        // Grabbed by the collar and pulled in.
        impactText = "グイッ";
        impactUntil = Time.time + 0.5f;
        player.shake = 0.08f;
        Vector3 from = player.transform.position;
        Vector3 to = s.transform.position; to.y = from.y;
        Vector3 pulled = Vector3.MoveTowards(from, to, Mathf.Max(0f, Vector3.Distance(from, to) - 0.75f));
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            player.transform.position = Vector3.Lerp(from, pulled, t / 0.25f);
            player.SetPitch(Mathf.Lerp(0f, -10f, t / 0.25f));
            yield return null;
        }
        player.transform.position = pulled;
        yield return new WaitForSeconds(0.7f);

        // Headbutt.
        impactText = "ゴンッ";
        impactUntil = Time.time + 0.6f;
        redFlashUntil = Time.time + 0.35f;
        GameAudio.Impact(true);
        player.shake = 0.35f;
        fade = 0.55f;
        yield return new WaitForSeconds(0.2f);
        player.shake = 0.05f;
        player.eyeHeight = 0.3f;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            player.SetPitch(Mathf.Lerp(-10f, 45f, Mathf.SmoothStep(0f, 1f, t / 0.6f)));
            fade = Mathf.Lerp(0.55f, 0.2f, t / 0.6f);
            yield return null;
        }
        yield return new WaitForSeconds(0.5f);

        yield return Blows(new[] { "ドガッ", "ドガッ", "ゴッ", "ドガッ" }, 0.17f, 0.85f);
        yield return SenpaiSays("……こいつ、もう練習に出すな。", 2.4f, 0f);
        yield return RoamGameOver("先輩に、しつこく話しかけた。");
    }

    // Sitting on the bench: a senior walks over, slaps the player and makes them stand.
    IEnumerator BenchSlapRoutine(Transform bench, Vector3 seatPoint)
    {
        BeginRoamEvent();
        var s = NearestSenior(seatPoint);
        Vector3 sPos = s.transform.position;
        Quaternion sRot = s.transform.rotation;

        // Sit down, facing the field (the bench's open side is its +Z).
        Vector3 outward = bench.forward; outward.y = 0f; outward.Normalize();
        float seatYaw = Quaternion.LookRotation(outward).eulerAngles.y;
        Vector3 standPos = new Vector3(seatPoint.x, player.transform.position.y, seatPoint.z) + outward * 0.9f;
        player.Controller.enabled = false;
        yield return Fade(1f, 0.25f);
        player.transform.position = new Vector3(seatPoint.x, player.transform.position.y, seatPoint.z) + outward * 0.15f;
        player.SetYaw(seatYaw);
        player.SetPitch(0f);
        player.eyeHeight = 1.05f;
        yield return Fade(0f, 0.25f);
        yield return new WaitForSeconds(1.8f);

        senpaiLine = "おい！！";
        senpaiLineUntil = Time.time + 1.2f;
        player.shake = 0.06f;
        yield return new WaitForSeconds(0.3f);
        player.shake = 0f;
        yield return new WaitForSeconds(0.8f);

        // Cut: the senior is standing over the player.
        yield return Fade(1f, 0.3f);
        letterbox = true;
        s.StopWander();
        s.transform.position = new Vector3(seatPoint.x, sPos.y, seatPoint.z) + outward * 1.15f;
        s.FaceTowards(player.transform.position);
        player.SetPitch(-18f);
        yield return new WaitForSeconds(0.3f);
        yield return Fade(0f, 0.3f);

        yield return SenpaiSays("1年がベンチに座っていいなんて、誰が言った？", 2.4f, 0f);

        // The slap: the view whips to the side.
        impactText = "バチンッ";
        impactUntil = Time.time + 0.7f;
        redFlashUntil = Time.time + 0.3f;
        GameAudio.Impact(false);
        player.shake = 0.18f;
        for (float t = 0f; t < 0.1f; t += Time.deltaTime)
        {
            player.SetYaw(seatYaw + Mathf.Lerp(0f, 42f, t / 0.1f));
            yield return null;
        }
        player.shake = 0.03f;
        yield return new WaitForSeconds(0.7f);
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            player.SetYaw(seatYaw + Mathf.Lerp(42f, 0f, Mathf.SmoothStep(0f, 1f, t / 0.6f)));
            yield return null;
        }
        player.SetYaw(seatYaw);
        player.shake = 0f;

        yield return SenpaiSays("立てコラ。1年のケツが乗っていいのは、地面だけだ。", 2f, 0f);
        player.eyeHeight = 1.6f;
        player.SetPitch(0f);
        yield return new WaitForSeconds(0.9f);
        yield return SenpaiSays("次やったら、これじゃ済まねえぞ。", 2f, 0f);

        yield return Fade(1f, 0.3f);
        s.transform.position = sPos;
        s.transform.rotation = sRot;
        player.transform.position = standPos;
        yield return new WaitForSeconds(0.2f);
        yield return Fade(0f, 0.3f);
        EndRoamEvent();
    }

    // Talking to a senior a second time: beaten up on the spot, then left on the ground.
    IEnumerator SeniorBeatingRoutine(Npc s)
    {
        BeginRoamEvent();
        letterbox = true;
        s.FaceTowards(player.transform.position);
        player.SetYaw(YawTowards(player.transform.position, s.transform.position));
        player.SetPitch(0f);
        player.Controller.enabled = false;

        yield return SenpaiSays("……さっき言ったよな。余計なことはすんなって。", 2.6f, 0f);
        yield return SenpaiSays("1年が気安く話しかけてんじゃねえよ。", 2f, 0f);

        string[] blows = { "ドガッ", "ゴッ", "ドガッ" };
        for (int i = 0; i < blows.Length; i++)
        {
            impactText = blows[i];
            impactUntil = Time.time + 0.3f;
            redFlashUntil = Time.time + 0.35f;
            GameAudio.Impact(blows[i] == "ドガッ");
            player.shake = 0.3f;
            if (i == 0) player.eyeHeight = 0.9f;
            if (i == 1) { player.eyeHeight = 0.35f; player.SetPitch(40f); }
            yield return new WaitForSeconds(0.15f);
            player.shake = 0.04f;
            fade = Mathf.Min(0.75f, fade + 0.25f);
            yield return new WaitForSeconds(Random.Range(0.35f, 0.5f));
        }
        player.shake = 0f;
        yield return SenpaiSays("……二度と話しかけんな。", 2.2f, 0f);
        yield return Fade(1f, 0.8f);
        yield return new WaitForSeconds(1.2f);

        // Getting back up.
        player.eyeHeight = 1.6f;
        player.SetPitch(0f);
        letterbox = false;
        yield return Fade(0f, 1.2f);
        EndRoamEvent();
    }

    void StartPound()
    {
        StopAllCoroutines();
        StartCoroutine(PoundRoutine());
    }

    // Never answering on someone else's turn: dragged to the ground and beaten. Instant game over.
    IEnumerator PoundRoutine()
    {
        CurrentPhase = Phase.Cutscene;
        gameOverReason = "返事をサボりすぎた。";
        replyWindow = false;
        meterActive = false;
        turnLabel = null;
        replyCount = null;
        player.canLook = false;
        player.shake = 0f;

        var cap = senpais[0];
        senpaiLine = "……おい。そこの、黙ってる奴。";
        senpaiLineUntil = Time.time + 1.8f;
        AddShout(cap.head, cap.displayName, senpaiLine, 1f, 1.8f, false);
        yield return new WaitForSeconds(1.6f);

        // Cut: the captain is standing over the seated player.
        yield return Fade(1f, 0.35f);
        letterbox = true;
        shouts.Clear();
        player.SetPitch(-22f);
        Vector3 fwd = Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward;
        Vector3 capPos = player.transform.position + fwd * 1.0f;
        capPos.y = cap.transform.position.y;
        cap.StopWander();
        cap.SetSitting(false);
        cap.transform.position = capPos;
        cap.FaceTowards(player.transform.position);
        yield return new WaitForSeconds(0.4f);
        yield return Fade(0f, 0.35f);

        yield return SenpaiSays("お前、さっきから何回も返事サボってるよな。", 2.2f, 0f);
        yield return SenpaiSays("聞こえねえなら、聞こえるようにしてやるよ。", 2.0f, 0f);

        // Dragged down: the view slams to the ground and looks up at him.
        impactText = "ガッ";
        GameAudio.Impact(false);
        impactUntil = Time.time + 0.6f;
        player.shake = 0.2f;
        player.eyeHeight = 0.22f;
        Vector3 over = player.transform.position + fwd * 0.5f;
        over.y = capPos.y;
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            player.SetPitch(Mathf.Lerp(-22f, -64f, t / 0.4f));
            cap.transform.position = Vector3.Lerp(capPos, over, t / 0.4f);
            yield return null;
        }
        player.SetPitch(-64f);
        player.shake = 0f;
        yield return new WaitForSeconds(0.6f);

        // Pounding: each blow darkens the screen.
        string[] blows = { "ドガッ", "ゴッ", "ドガッ", "ゴッ", "ドガッ" };
        foreach (var b in blows)
        {
            impactText = b;
            GameAudio.Impact(b == "ドガッ");
            impactUntil = Time.time + 0.3f;
            redFlashUntil = Time.time + 0.35f;
            player.shake = 0.3f;
            yield return new WaitForSeconds(0.15f);
            player.shake = 0.04f;
            fade = Mathf.Min(0.8f, fade + 0.16f);
            yield return new WaitForSeconds(Random.Range(0.3f, 0.5f));
        }
        player.shake = 0f;
        yield return SenpaiSays("……次。こいつの代わりにやる奴、前に出ろ。", 2.8f, 0f);
        yield return Fade(1f, 1.2f);
        yield return new WaitForSeconds(0.6f);
        letterbox = false;
        CurrentPhase = Phase.GameOver;
    }

    IEnumerator WaitAdvance()
    {
        yield return null; // skip the frame of the previous press
        while (!AdvancePressed()) yield return null;
    }

    // ---------- Gather ----------

    void BuildSeats()
    {
        int n = columns * rows;
        seats = new Vector3[n];
        seatNpc = new Npc[n];
        int k = 0;
        for (int i = 0; i < n; i++)
        {
            int col = i / rows, row = i % rows;
            seats[i] = formationOrigin + new Vector3(col * columnSpacing, 0f, row * rowSpacing);
            if (i == playerSeat) continue;
            if (k < freshmen.Count) seatNpc[i] = freshmen[k++];
        }
    }

    Vector3 FormationCenterFront => formationOrigin + new Vector3((columns - 1) * columnSpacing * 0.5f, 0f, -3.5f);

    IEnumerator GatherRoutine()
    {
        CurrentPhase = Phase.Gather;
        interaction.CloseAndDisable();
        player.canMove = false;

        var cap = senpais[0];
        bigCall = "1年！！";
        bigCallUntil = Time.time + 2.2f;
        AddShout(cap.head, cap.displayName, "1年！！", 1f, 2.2f);
        player.shake = 0.08f;
        yield return new WaitForSeconds(0.5f);
        player.shake = 0f;
        yield return new WaitForSeconds(0.4f);

        BuildSeats();
        var faceSenpai = Quaternion.LookRotation(Vector3.back);
        for (int i = 0; i < seats.Length; i++)
        {
            var n = seatNpc[i];
            if (n == null) continue;
            n.StopWander();
            StartCoroutine(n.RunTo(seats[i], Random.Range(4.5f, 6.5f)));
        }
        Vector3 front = FormationCenterFront;
        for (int i = 0; i < senpais.Count; i++)
        {
            var s = senpais[i];
            s.StopWander();
            float offset = (i - (senpais.Count - 1) * 0.5f) * 1.8f;
            StartCoroutine(s.RunTo(front + new Vector3(offset, 0f, 0f), 2.5f));
        }

        yield return MovePlayerTo(seats[playerSeat]);

        float t = 0f;
        while (t < 8f && seatNpc.Length > 0 && System.Array.Exists(seatNpc, n => n != null && n.Moving))
        {
            t += Time.deltaTime;
            yield return null;
        }
        for (int i = 0; i < seats.Length; i++)
        {
            var n = seatNpc[i];
            if (n == null) continue;
            n.transform.position = seats[i];
            n.transform.rotation = faceSenpai;
        }
        foreach (var s in senpais) s.transform.rotation = Quaternion.LookRotation(Vector3.forward);

        yield return new WaitForSeconds(0.4f);
        foreach (var n in seatNpc) if (n != null) n.SetSitting(true);
        player.eyeHeight = 0.95f;
        yield return new WaitForSeconds(1.2f);

        // ---------- Rule talk ----------
        CurrentPhase = Phase.Explain;
        dialogSpeaker = cap.displayName;
        foreach (var line in RuleTalk)
        {
            dialogLine = line;
            yield return WaitAdvance();
        }
        dialogLine = null;
        showTutorial = true;
        yield return WaitAdvance();
        showTutorial = false;

        yield return DrillRoutine();
    }

    IEnumerator MovePlayerTo(Vector3 target, float endYaw = 180f)
    {
        player.Controller.enabled = false;
        Vector3 start = player.transform.position;
        target.y = start.y;
        float dist = Vector3.Distance(start, target);
        float duration = Mathf.Clamp(dist / 6f, 1.2f, 6f);
        float startYaw = player.Yaw;
        Vector3 dir = target - start;
        float runYaw = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir).eulerAngles.y : startYaw;
        player.SetPitch(0f);

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            player.transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, k));
            float yaw = k < 0.75f
                ? Mathf.LerpAngle(startYaw, runYaw, Mathf.Clamp01(k * 4f))
                : Mathf.LerpAngle(runYaw, endYaw, (k - 0.75f) * 4f);
            player.SetYaw(yaw);
            yield return null;
        }
        player.transform.position = target;
        player.SetYaw(endYaw);
    }

    static float YawTowards(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
    }

    IEnumerator TurnPlayerTo(float yaw, float duration = 0.6f)
    {
        float start = player.Yaw;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            player.SetYaw(Mathf.LerpAngle(start, yaw, Mathf.SmoothStep(0f, 1f, t / duration)));
            yield return null;
        }
        player.SetYaw(yaw);
    }

    Vector3 FormationCenter => formationOrigin + new Vector3((columns - 1) * columnSpacing * 0.5f, 0f, (rows - 1) * rowSpacing * 0.5f);

    // Seated first-years (and the player, if seated) turn to watch the pole.
    IEnumerator GroupFacePole()
    {
        foreach (var n in seatNpc) if (n != null && !n.Moving) n.FaceTowards(shoutSpot);
        yield return TurnPlayerTo(YawTowards(player.transform.position, shoutSpot));
    }

    // ---------- Drill ----------

    IEnumerator DrillRoutine()
    {
        CurrentPhase = Phase.Drill;

        // Pick who goes before the player; the player judges these turns.
        var order = new List<int>();
        for (int i = 0; i < seats.Length; i++) if (i != playerSeat && seatNpc[i] != null) order.Add(i);
        for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        if (order.Count > judgeTurns) order.RemoveRange(judgeTurns, order.Count - judgeTurns);

        // Each shouter is sent back and the next one sent out with the same call, so they pass each other.
        for (int i = 0; i < order.Count; i++)
        {
            string next = i + 1 < order.Count ? ShortName(seatNpc[order[i + 1]]) + "。" : "お前だ。";
            yield return NpcTurn(order[i], i > 0, next);
        }
        yield return PlayerTurn(order.Count > 0);
        yield return new WaitForSeconds(0.6f);

        turnLabel = null;
        foreach (var n in seatNpc) if (n != null) n.FaceTowards(FormationCenterFront);
        yield return TurnPlayerTo(180f);
        yield return ClearPunchRoutine();
        CurrentPhase = Phase.End;
    }

    void ShowReplies(int got, int total)
    {
        replyCount = $"返事 {got} / {total}人";
        replyCountUntil = Time.time + 1.6f;
    }

    static string ShortName(Npc n) => n.displayName.Replace("1年 ", "").Replace("(仮)", "");

    IEnumerator NpcTurn(int seat, bool alreadyCalled, string nextName)
    {
        var n = seatNpc[seat];
        turnLabel = $"{n.displayName} の番";
        if (!alreadyCalled) yield return SenpaiSays($"次、{ShortName(n)}。走れ！", 1.4f);

        n.SetSitting(false);
        StartCoroutine(n.RunTo(shoutSpot, shouterRunSpeed));
        yield return null;
        yield return GroupFacePole();
        while (n.Moving) yield return null;
        n.FaceTowards(FormationCenter);
        yield return new WaitForSeconds(0.5f);

        foreach (var phrase in Phrases)
            yield return NpcPhrase(n, phrase);

        yield return SenpaiSays($"よし、戻れ！ 次、{nextName}走れ！", 1.6f);
        StartCoroutine(ReturnToSeat(n, seat)); // the next shouter starts running while this one comes back
    }

    IEnumerator ReturnToSeat(Npc n, int seat)
    {
        yield return n.RunTo(seats[seat], shouterRunSpeed);
        n.FaceTowards(shoutSpot);
        n.SetSitting(true);
    }

    // One phrase from a distant shouter; repeats until it is loud and the player answered.
    IEnumerator NpcPhrase(Npc n, string phrase)
    {
        int attempt = 0;
        while (true)
        {
            attempt++;

            // The shout comes after an irregular pause. Answering before anything was shouted is a mistake.
            float wait = Random.Range(0.5f, 2.8f);
            bool early = false;
            yield return null;
            for (float t = 0f; t < wait; t += Time.deltaTime)
            {
                if (ReplyPressed()) { early = true; break; }
                yield return null;
            }
            if (early)
            {
                AddShout(null, "あなた", "押忍！！", 0.9f, 1f);
                ShowPlayerVoice("押忍！！", 0.06f, true);
                judgeMistakes++;
                redoCount++;
                yield return new WaitForSeconds(0.5f);
                if (AddAnger()) yield break;
                yield return SenpaiSays("まだ誰も何も言ってねえだろ！ 適当に返事してんじゃねえ！", 2f);
                continue;
            }

            bool loud = Random.value < Mathf.Min(0.9f, 0.5f + 0.15f * (attempt - 1));
            // Same words either way: how big the text looks is the only cue, and the two ranges sit close.
            float lv = loud ? Random.Range(0.66f, 1f) : Random.Range(0.25f, 0.5f);
            AddShout(n.head, n.displayName, phrase, lv, 1.1f);

            bool playerReplied = false;
            replyWindow = true;
            replyWindowLen = replySeconds;
            replyWindowEnd = Time.time + replyWindowLen;
            yield return null;
            while (Time.time < replyWindowEnd)
            {
                if (!playerReplied && ReplyPressed())
                {
                    playerReplied = true;
                    AddShout(null, "あなた", "押忍！！", 0.9f, 1f);
                    ShowPlayerVoice("押忍！！", 0.06f, true);
                }
                yield return null;
            }
            replyWindow = false;

            int got = playerReplied ? 1 : 0;
            foreach (var o in freshmen)
            {
                if (o == n) continue;
                if (loud || Random.value < 0.12f)
                {
                    got++;
                    AddShout(o.head, o.displayName, "押忍！！", 0.55f, 1f);
                }
            }
            ShowReplies(got, freshmen.Count);
            yield return new WaitForSeconds(0.9f);

            if (loud && playerReplied)
            {
                yield return SenpaiSays("よし！", 0.8f, 0f);
                break;
            }

            redoCount++;
            if (loud && !playerReplied)
            {
                judgeMistakes++;
                ignoredLoud++;
                if (ignoredLoud >= ignoreLimit) { StartPound(); yield break; }
                yield return SenpaiSays("おい、返事してねえ奴がいるぞ！ やり直し！", 1.8f);
            }
            else if (!loud && playerReplied)
            {
                judgeMistakes++;
                if (AddAnger()) yield break;
                yield return SenpaiSays("今のが聞こえたのか？ あ？ やり直し！", 1.8f);
            }
            else
            {
                yield return SenpaiSays("聞こえねえよ！ もう一回！", 1.5f);
            }
        }
    }

    IEnumerator PlayerShout(string phrase, int index, System.Action<bool> result)
    {
        // Later phrases: faster needle, narrower green zone. Speed and position change every try.
        float speed = 1.7f + 0.15f * index + Random.Range(-0.1f, 0.2f);
        meterPhrase = phrase;
        meterCenter = Random.Range(0.3f, 0.9f);
        meterWidth = Mathf.Max(0.08f, 0.13f - 0.01f * index);
        meterValue = 0f;
        meterActive = true;
        float t = 0f;
        int lateAt = meterLapLimit; // one lap = the needle going there and back
        yield return null;
        while (true)
        {
            t += Time.deltaTime;
            float travelled = t * speed;
            meterValue = Mathf.PingPong(travelled, 1f);
            if (ReplyPressed()) break; // Space or left click
            if (Mathf.FloorToInt(travelled / 2f) >= lateAt)
            {
                lateAt += meterLapLimit;
                senpaiLine = "遅えぞ、早くいえや！";
                senpaiLineUntil = Time.time + 1.6f;
                AddShout(senpais[0].head, senpais[0].displayName, senpaiLine, 1f, 1.6f, false);
                if (AddAnger()) yield break;
            }
            yield return null;
        }
        meterActive = false;
        float dist = Mathf.Abs(meterValue - meterCenter);
        bool hit = dist <= meterWidth * 0.5f;
        GameAudio.Judge(hit);
        float loud = hit ? 1f : Mathf.Clamp(0.5f - dist, 0.1f, 0.5f);
        string said = hit ? phrase : phrase.Replace("！！", "…");
        AddShout(null, "あなた", said, loud, 1.4f);
        // Accuracy 0..1: 1 at the center of the green zone, 0 at the bar's far end.
        float accuracy = hit ? 1f - dist / (meterWidth * 0.5f) : Mathf.Clamp01(1f - dist / 0.6f);
        ShowPlayerVoice(said, hit ? Mathf.Lerp(0.075f, 0.14f, accuracy) : Mathf.Lerp(0.02f, 0.05f, accuracy), hit);
        player.shake = hit ? 0.04f : 0f;
        yield return new WaitForSeconds(0.2f);
        player.shake = 0f;
        result(hit);
    }

    IEnumerator PlayerTurn(bool alreadyCalled)
    {
        turnLabel = "あなた の番";
        if (!alreadyCalled) yield return SenpaiSays("次、お前だ。走れ！", 1.4f);

        player.eyeHeight = 1.6f;
        yield return MovePlayerTo(shoutSpot, YawTowards(shoutSpot, FormationCenter));
        yield return new WaitForSeconds(0.5f);

        for (int pi = 0; pi < Phrases.Length; pi++)
        {
            string phrase = Phrases[pi];
            while (true)
            {
                bool hit = false;
                yield return PlayerShout(phrase, pi, h => hit = h);
                yield return new WaitForSeconds(0.3f);
                int got = 0;
                foreach (var o in freshmen)
                {
                    if (hit || Random.value < 0.1f)
                    {
                        got++;
                        AddShout(o.head, o.displayName, "押忍！！", 0.55f, 1f);
                    }
                }
                ShowReplies(got, freshmen.Count);
                yield return new WaitForSeconds(0.9f);
                if (hit)
                {
                    yield return SenpaiSays("よし！", 0.8f, 0f);
                    break;
                }
                redoCount++;
                if (AddAnger()) yield break;
                yield return SenpaiSays("聞こえねえよ！ もう一回！", 1.4f);
            }
        }

        yield return SenpaiSays("よし、戻れ！", 1.2f);
        yield return MovePlayerTo(seats[playerSeat], YawTowards(seats[playerSeat], shoutSpot));
        player.eyeHeight = 0.95f;
    }

    // ---------- UI ----------

    void DrawCutsceneOverlay(float w, float h, Camera cam)
    {
        if (Time.time < redFlashUntil)
            GameText.Fill(new Rect(0, 0, w, h), new Color(0.7f, 0f, 0f, 0.45f * (redFlashUntil - Time.time) / 0.35f));

        if (letterbox)
        {
            GameText.Fill(new Rect(0, 0, w, h * 0.12f), Color.black);
            GameText.Fill(new Rect(0, h * 0.88f, w, h * 0.12f), Color.black);
        }

        if (fade > 0f)
            GameText.Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, fade));

        if (!string.IsNullOrEmpty(impactText) && Time.time < impactUntil)
            GameText.Shadowed(new Rect(0, h * 0.3f, w, h * 0.25f), impactText,
                GameText.Style(0.16f, new Color(1f, 0.25f, 0.15f), TextAnchor.MiddleCenter, true));

        if (!string.IsNullOrEmpty(senpaiLine) && Time.time < senpaiLineUntil)
            GameText.Wrapped(new Rect(w * 0.05f, h * 0.72f, w * 0.9f, h * 0.12f), senpaiLine,
                GameText.Style(0.042f, new Color(1f, 0.45f, 0.35f), TextAnchor.MiddleCenter, true));
    }

    bool RetryButton(float w, float h)
    {
        var st = new GUIStyle(GUI.skin.button) { font = GameText.Font, fontSize = GameText.Px(0.034f) };
        st.normal.textColor = Color.white;
        st.hover.textColor = new Color(1f, 0.85f, 0.4f);
        float bw = Mathf.Min(w * 0.4f, h * 0.6f);
        return GUI.Button(new Rect((w - bw) / 2f, h * 0.72f, bw, h * 0.08f), "もう一度　[R]", st);
    }

    void OnGUI()
    {
        if (GameMenu.I != null && GameMenu.I.ShowingTitle) return; // no HUD under the title
        float w = Screen.width, h = Screen.height;
        var cam = Camera.main;

        if (CurrentPhase == Phase.End)
        {
            GameText.Fill(new Rect(0, 0, w, h), Color.black);
            GameText.Shadowed(new Rect(0, h * 0.14f, w, h * 0.16f), "GAME CLEAR",
                GameText.Style(0.11f, new Color(0.92f, 0.9f, 0.85f), TextAnchor.MiddleCenter, true));
            GameText.Shadowed(new Rect(0, h * 0.33f, w, h * 0.12f), "野球がしたかった。ただ、それだけだった。",
                GameText.Style(0.05f, Color.white));
            GameText.Shadowed(new Rect(0, h * 0.5f, w, h * 0.08f), $"やり直し {redoCount}回　／　返事の判定ミス {judgeMistakes}回",
                GameText.Style(0.032f, new Color(0.8f, 0.8f, 0.8f)));
            if (RetryButton(w, h)) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        if (CurrentPhase == Phase.GameOver)
        {
            GameText.Fill(new Rect(0, 0, w, h), Color.black);
            GameText.Shadowed(new Rect(0, h * 0.28f, w, h * 0.16f), "GAME OVER",
                GameText.Style(0.11f, new Color(0.85f, 0.12f, 0.1f), TextAnchor.MiddleCenter, true));
            GameText.Shadowed(new Rect(0, h * 0.46f, w, h * 0.08f), gameOverReason,
                GameText.Style(0.036f, Color.white));
            GameText.Shadowed(new Rect(0, h * 0.55f, w, h * 0.07f), $"やり直し {redoCount}回　／　返事の判定ミス {judgeMistakes}回",
                GameText.Style(0.03f, new Color(0.8f, 0.8f, 0.8f)));
            if (RetryButton(w, h)) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        if (CurrentPhase == Phase.Cutscene)
        {
            DrawCutsceneOverlay(w, h, cam);
            return;
        }

        // World-space shout labels: size and opacity follow loudness.
        if (cam != null)
        {
            foreach (var s in shouts)
            {
                if (s.anchor == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(s.anchor.position + Vector3.up * 0.45f);
                if (sp.z < 0f) continue;
                float fade = Mathf.Clamp01((s.until - Time.time) * 3f);
                var col = new Color(1f, 1f, 1f, (0.35f + 0.65f * s.loud) * fade);
                var st = GameText.Style(Mathf.Lerp(0.02f, 0.055f, s.loud), col, TextAnchor.LowerCenter, s.loud > 0.7f);
                GameText.Shadowed(new Rect(sp.x - w * 0.25f, h - sp.y - h * 0.1f, w * 0.5f, h * 0.1f), s.text, st);
            }
        }

        // Clock
        string clock = CurrentPhase == Phase.FreeRoam
            ? $"6:{Mathf.Min(59, 55 + Mathf.FloorToInt(roamTimer / freeRoamSeconds * 5f)):00}"
            : "7:00";
        GameText.Shadowed(new Rect(w - h * 0.3f, h * 0.02f, h * 0.27f, h * 0.07f), "AM " + clock,
            GameText.Style(0.045f, Color.white, TextAnchor.UpperRight, true));

        if (CurrentPhase == Phase.FreeRoam)
        {
            GameText.Shadowed(new Rect(h * 0.03f, h * 0.02f, w * 0.7f, h * 0.06f), "朝7時の集合まで、グラウンドで待機",
                GameText.Style(0.032f, Color.white, TextAnchor.UpperLeft, true));
            string hint = Cursor.lockState == CursorLockMode.Locked
                ? "WASD：移動　Shift：走る　マウス：視点　▼が出たらクリック：話しかける　T：7時まで飛ばす"
                : "クリックで操作開始";
            GameText.Shadowed(new Rect(h * 0.03f, h * 0.075f, w * 0.9f, h * 0.05f), hint,
                GameText.Style(0.024f, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft));
        }

        // Turn label
        if (CurrentPhase == Phase.Drill && !string.IsNullOrEmpty(turnLabel))
            GameText.Shadowed(new Rect(h * 0.03f, h * 0.02f, w * 0.6f, h * 0.06f), turnLabel,
                GameText.Style(0.036f, new Color(1f, 0.9f, 0.5f), TextAnchor.UpperLeft, true));

        // Player's shout
        if (CurrentPhase == Phase.Drill && !string.IsNullOrEmpty(voiceText) && Time.time - voiceStart < VoiceDuration)
        {
            float age = Time.time - voiceStart;
            float pop = 1f + 0.25f * Mathf.Clamp01(1f - age / 0.12f); // brief punch-in
            float alpha = Mathf.Clamp01((VoiceDuration - age) / 0.4f);
            var col = voiceStrong ? new Color(1f, 1f, 1f, alpha) : new Color(0.75f, 0.75f, 0.8f, alpha * 0.8f);
            GameText.Shadowed(new Rect(0, h * 0.3f, w, h * 0.3f), voiceText,
                GameText.Style(voiceSize * pop, col, TextAnchor.MiddleCenter, voiceStrong));
        }

        // Senpai anger meter
        if (CurrentPhase == Phase.Drill)
        {
            bool flash = Time.time < angerFlashUntil;
            float jx = flash ? Random.Range(-4f, 4f) : 0f;
            float bx = w - h * 0.03f - w * 0.28f + jx, by = h * 0.11f;
            GameText.Shadowed(new Rect(bx, by, w * 0.28f, h * 0.045f), "先輩の怒り",
                GameText.Style(0.026f, flash ? new Color(1f, 0.3f, 0.2f) : Color.white, TextAnchor.UpperLeft, true));
            var bar = new Rect(bx, by + h * 0.05f, w * 0.28f, h * 0.025f);
            GameText.Fill(new Rect(bar.x - 2, bar.y - 2, bar.width + 4, bar.height + 4), Color.black);
            GameText.Fill(bar, new Color(0.2f, 0.2f, 0.22f));
            float k = angerMax > 0 ? (float)anger / angerMax : 0f;
            GameText.Fill(new Rect(bar.x, bar.y, bar.width * k, bar.height),
                Color.Lerp(new Color(1f, 0.75f, 0.2f), new Color(0.9f, 0.1f, 0.05f), k));
            for (int i = 1; i < angerMax; i++)
                GameText.Fill(new Rect(bar.x + bar.width * i / angerMax - 1, bar.y, 2, bar.height), Color.black);
        }

        // Voice log (bottom-left)
        if (CurrentPhase == Phase.Drill || CurrentPhase == Phase.Gather)
        {
            float y = h * 0.62f;
            for (int i = 0; i < voiceLog.Count; i++)
            {
                var s = voiceLog[i];
                float age = Time.time - (s.until - 1f);
                if (age > 4f) continue;
                var st = GameText.Style(Mathf.Lerp(0.022f, 0.032f, s.loud), new Color(1f, 1f, 1f, 0.5f + 0.5f * s.loud), TextAnchor.MiddleLeft, s.loud > 0.7f);
                GameText.Shadowed(new Rect(h * 0.03f, y, w * 0.6f, h * 0.05f), $"{s.speaker}：{s.text}", st);
                y += h * 0.05f;
            }
        }

        // Reply count
        if (!string.IsNullOrEmpty(replyCount) && Time.time < replyCountUntil)
            GameText.Shadowed(new Rect(0, h * 0.14f, w, h * 0.06f), replyCount,
                GameText.Style(0.036f, new Color(0.7f, 1f, 0.7f), TextAnchor.MiddleCenter, true));

        // Senpai line (top)
        if (!string.IsNullOrEmpty(senpaiLine) && Time.time < senpaiLineUntil)
            GameText.Wrapped(new Rect(w * 0.05f, h * 0.2f, w * 0.9f, h * 0.1f), senpaiLine,
                GameText.Style(0.045f, new Color(1f, 0.45f, 0.35f), TextAnchor.MiddleCenter, true));

        // Big call
        if (!string.IsNullOrEmpty(bigCall) && Time.time < bigCallUntil)
            GameText.Shadowed(new Rect(0, h * 0.3f, w, h * 0.25f), bigCall,
                GameText.Style(0.16f, new Color(1f, 0.3f, 0.2f), TextAnchor.MiddleCenter, true));

        // Rule talk dialog
        if (!string.IsNullOrEmpty(dialogLine))
        {
            var box = new Rect(w * 0.08f, h * 0.68f, w * 0.84f, h * 0.25f);
            GameText.Fill(box, new Color(0f, 0f, 0f, 0.78f));
            GameText.Shadowed(new Rect(box.x + h * 0.03f, box.y + h * 0.015f, box.width, h * 0.05f), dialogSpeaker,
                GameText.Style(0.032f, new Color(1f, 0.55f, 0.45f), TextAnchor.UpperLeft, true));
            GameText.Wrapped(new Rect(box.x + h * 0.03f, box.y + h * 0.07f, box.width - h * 0.06f, box.height - h * 0.1f), dialogLine,
                GameText.Style(0.042f, Color.white, TextAnchor.UpperLeft));
            GameText.Shadowed(new Rect(box.x, box.yMax - h * 0.05f, box.width - h * 0.02f, h * 0.045f), "[Space] 次へ",
                GameText.Style(0.024f, new Color(1f, 1f, 1f, 0.7f), TextAnchor.LowerRight));
        }

        // Controls card
        if (showTutorial)
        {
            var box = new Rect(w * 0.12f, h * 0.1f, w * 0.76f, h * 0.78f);
            GameText.Fill(box, new Color(0.05f, 0.05f, 0.08f, 0.88f));
            GameText.Shadowed(new Rect(box.x, box.y + h * 0.03f, box.width, h * 0.07f), "声出し練習",
                GameText.Style(0.05f, Color.white, TextAnchor.MiddleCenter, true));
            string body =
                "■ 他の1年の番（ライトポールから叫ぶ）\n声が大きいと思ったら、すぐ [Space] かクリックで「押忍！！」と返事。\n小さいと思ったら黙っていろ。叫ぶ前に返事するな。\n\n" +
                "■ 自分の番（ライトポールまで走る）\n動くメーターを、緑の範囲で [Space] かクリックで止めろ。\n5つ全部に返事が来るまで、やり直しになる。モタモタするな。\n\n" +
                "■ 先輩の怒り\n間違った返事、自分の番での失敗や遅れで溜まる。満タンで終わりだ。\n大きい声を無視し続けても、終わりだ。";
            GameText.Shadowed(new Rect(box.x + h * 0.05f, box.y + h * 0.12f, box.width - h * 0.1f, box.height - h * 0.2f), body,
                GameText.Style(0.03f, Color.white, TextAnchor.UpperLeft));
            GameText.Shadowed(new Rect(box.x, box.yMax - h * 0.07f, box.width, h * 0.05f), "[Space] 始める",
                GameText.Style(0.028f, new Color(1f, 0.9f, 0.5f)));
        }

        // Other first-years' turns: the how-to-answer line stays on screen the whole turn.
        bool othersTurn = CurrentPhase == Phase.Drill && !meterActive && !string.IsNullOrEmpty(turnLabel) && turnLabel != "あなた の番";
        if (othersTurn)
            GameText.Shadowed(new Rect(0, h * 0.78f, w, h * 0.06f), "声が大きいと思ったら [Space]／クリック で「押忍！！」　小さければ黙れ",
                GameText.Style(0.03f, replyWindow ? Color.white : new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, true));

        // Reply window
        if (replyWindow)
        {
            float remain = Mathf.Clamp01((replyWindowEnd - Time.time) / replyWindowLen);
            var bar = new Rect(w * 0.35f, h * 0.85f, w * 0.3f, h * 0.015f);
            GameText.Fill(bar, new Color(0f, 0f, 0f, 0.6f));
            GameText.Fill(new Rect(bar.x, bar.y, bar.width * remain, bar.height), new Color(1f, 0.9f, 0.5f));
        }

        // Shout meter
        if (meterActive)
        {
            GameText.Shadowed(new Rect(0, h * 0.68f, w, h * 0.07f), $"「{meterPhrase}」　[Space]／クリック で叫ぶ",
                GameText.Style(0.038f, Color.white, TextAnchor.MiddleCenter, true));
            var bar = new Rect(w * 0.2f, h * 0.77f, w * 0.6f, h * 0.05f);
            GameText.Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), Color.black);
            GameText.Fill(bar, new Color(0.25f, 0.25f, 0.28f));
            GameText.Fill(new Rect(bar.x + bar.width * (meterCenter - meterWidth * 0.5f), bar.y, bar.width * meterWidth, bar.height),
                new Color(0.25f, 0.85f, 0.3f));
            float x = bar.x + bar.width * meterValue;
            GameText.Fill(new Rect(x - 3, bar.y - h * 0.015f, 6, bar.height + h * 0.03f), Color.white);
            GameText.Shadowed(new Rect(bar.x, bar.yMax + 4, bar.width * 0.5f, h * 0.04f), "小",
                GameText.Style(0.024f, Color.white, TextAnchor.UpperLeft));
            GameText.Shadowed(new Rect(bar.x + bar.width * 0.5f, bar.yMax + 4, bar.width * 0.5f, h * 0.04f), "大",
                GameText.Style(0.024f, Color.white, TextAnchor.UpperRight));
        }
    }
}
