using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Title screen on load, and an Esc menu (resume / volume / back to title) during play.
// Added at runtime by GameDirector so the shared scene does not change.
// In the browser, Esc first releases the mouse lock, so losing the lock also opens the menu.
public class GameMenu : MonoBehaviour
{
    public static GameMenu I { get; private set; }

    enum State { Title, Playing, Paused }

    public FirstPersonController player;
    public GameDirector director;
    float pausedAt;

    State state = State.Title;
    bool everLocked;
    float volume;

    public bool Blocking => state != State.Playing;
    public bool ShowingTitle => state == State.Title;

    void Awake()
    {
        I = this;
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat("volume", 0.8f));
        AudioListener.volume = volume;
    }

    // Title: the world keeps moving (first-years wander) and the camera drifts; only the player is frozen.
    float titleYaw, titleTime;

    void Start()
    {
        if (player != null)
        {
            player.enabled = false;
            titleYaw = player.Yaw;
        }
        Time.timeScale = 1f;
    }

    void TitleCamera()
    {
        if (player == null || player.cameraPivot == null) return;
        titleTime += Time.unscaledDeltaTime;
        float yaw = titleYaw + Mathf.Sin(titleTime * 0.11f) * 16f;
        float pitch = -2f + Mathf.Sin(titleTime * 0.17f + 1f) * 2.5f;
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        player.cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        player.cameraPivot.localPosition = new Vector3(Mathf.Sin(titleTime * 0.23f) * 0.25f, player.eyeHeight + Mathf.Sin(titleTime * 0.31f) * 0.06f, 0f);
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        Time.timeScale = 1f;
    }

    void SetWorldRunning(bool on)
    {
        if (player != null) player.enabled = on;
        Time.timeScale = on ? 1f : 0f;
    }

    void StartPlaying()
    {
        if (state == State.Title && player != null)
        {
            player.SetYaw(titleYaw);
            player.SetPitch(0f);
        }
        state = State.Playing;
        everLocked = false;
        SetWorldRunning(true);
        // On the result screens the cursor stays free.
        bool ended = director != null && director.Ended;
        Cursor.lockState = ended ? CursorLockMode.None : CursorLockMode.Locked;
    }

    void Pause()
    {
        shakeCount = 0;
        shakeDir = 0;
        state = State.Paused;
        pausedAt = Time.unscaledTime;
        SetWorldRunning(false);
        Cursor.lockState = CursorLockMode.None;
    }

    void BackToTitle()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void Update()
    {
        if (state == State.Title) TitleCamera();
        var kb = Keyboard.current;
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
        if (state == State.Paused)
        {
            // Esc again closes the menu (not the same press that opened it).
            if (esc && Time.unscaledTime - pausedAt > 0.3f) StartPlaying();
            return;
        }
        if (state != State.Playing) return;
        if (director != null && director.Ended)
        {
            // Result screens show the cursor on purpose; only Esc opens the menu there.
            everLocked = false;
            if (esc) Pause();
            return;
        }
        if (Cursor.lockState == CursorLockMode.Locked) everLocked = true;
        else if (everLocked)
        {
            // The browser took the mouse lock away (Esc, another window taking focus, tab switch).
            // Logged so an unexpected loss can be traced from the browser console.
            if (!esc) Debug.Log($"[GameMenu] mouse lock lost without Esc at {Time.realtimeSinceStartup:F1}s, focused={Application.isFocused}");
            esc = true;
        }
        // Other ways out for players who do not know Esc: right click, or shaking the mouse left and right.
        var mouse = Mouse.current;
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            if (mouse.rightButton.wasPressedThisFrame) esc = true;
            if (ShakeDetected(mouse.delta.ReadValue().x)) esc = true;
        }
        if (esc) Pause();
    }

    // Shake = several fast left/right reversals within a short time. Normal looking around does not do this.
    const float ShakeSpeed = 25f;   // pixels per frame that count as a fast move
    const float ShakeWindow = 1.0f; // seconds
    const int ShakeReversals = 6;
    int shakeDir, shakeCount;
    float shakeStart;

    bool ShakeDetected(float dx)
    {
        float now = Time.unscaledTime;
        if (shakeCount > 0 && now - shakeStart > ShakeWindow) { shakeCount = 0; shakeDir = 0; }
        if (Mathf.Abs(dx) < ShakeSpeed) return false;
        int dir = dx > 0f ? 1 : -1;
        if (dir == shakeDir) return false;
        if (shakeCount == 0) shakeStart = now;
        shakeDir = dir;
        shakeCount++;
        if (shakeCount < ShakeReversals) return false;
        shakeCount = 0;
        shakeDir = 0;
        return true;
    }

    GUIStyle ButtonStyle(float size)
    {
        var s = new GUIStyle(GUI.skin.button) { font = GameText.Font, fontSize = GameText.Px(size) };
        s.normal.textColor = Color.white;
        s.hover.textColor = new Color(1f, 0.85f, 0.4f);
        return s;
    }

    void VolumeSlider(Rect r, float h)
    {
        GameText.Shadowed(new Rect(r.x, r.y, r.width, h * 0.05f), $"音量　{Mathf.RoundToInt(volume * 100f)}%",
            GameText.Style(0.03f, Color.white));
        float v = GUI.HorizontalSlider(new Rect(r.x + r.width * 0.1f, r.y + h * 0.065f, r.width * 0.8f, h * 0.03f), volume, 0f, 1f);
        if (!Mathf.Approximately(v, volume))
        {
            volume = v;
            AudioListener.volume = v;
            PlayerPrefs.SetFloat("volume", v);
        }
    }

    void OnGUI()
    {
        if (state == State.Playing)
        {
            // Always-visible way out.
            float sw = Screen.width, sh = Screen.height;
            GameText.Shadowed(new Rect(sw - sh * 0.62f, sh * 0.955f, sh * 0.6f, sh * 0.04f), "[Esc]・右クリック：メニュー",
                GameText.Style(0.022f, new Color(1f, 1f, 1f, 0.6f), TextAnchor.LowerRight));
            return;
        }
        // Clicks during the Unity logo must not start the game (or ask for the mouse lock) blind.
        if (!UnityEngine.Rendering.SplashScreen.isFinished) return;
        GUI.depth = -100; // draw over the game UI
        float w = Screen.width, h = Screen.height;
        float bw = Mathf.Min(w * 0.5f, h * 0.7f), bh = h * 0.08f, bx = (w - bw) / 2f;

        if (state == State.Title)
        {
            GameText.Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.72f));
            GameText.Shadowed(new Rect(0, h * 0.16f, w, h * 0.16f), "BASEBALL PRISON",
                GameText.Style(0.12f, new Color(0.92f, 0.9f, 0.85f), TextAnchor.MiddleCenter, true));
            GameText.Shadowed(new Rect(0, h * 0.32f, w, h * 0.06f), "野球がしたかった。ただ、それだけだった。",
                GameText.Style(0.034f, new Color(0.85f, 0.3f, 0.25f)));
            if (GUI.Button(new Rect(bx, h * 0.5f, bw, bh), "はじめる", ButtonStyle(0.04f))) StartPlaying();
            VolumeSlider(new Rect(bx, h * 0.63f, bw, h * 0.1f), h);
            GameText.Shadowed(new Rect(0, h * 0.86f, w, h * 0.05f), "プレイ中は [Esc]・右クリック・マウスを左右に素早く振る でメニュー",
                GameText.Style(0.024f, new Color(1f, 1f, 1f, 0.6f)));
            return;
        }

        // Paused
        GameText.Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.65f));
        GameText.Shadowed(new Rect(0, h * 0.15f, w, h * 0.1f), "メニュー",
            GameText.Style(0.07f, Color.white, TextAnchor.MiddleCenter, true));
        if (GUI.Button(new Rect(bx, h * 0.32f, bw, bh), "ゲームに戻る　[Esc]", ButtonStyle(0.036f))) StartPlaying();
        VolumeSlider(new Rect(bx, h * 0.45f, bw, h * 0.1f), h);
        if (GUI.Button(new Rect(bx, h * 0.6f, bw, bh), "タイトルに戻る", ButtonStyle(0.036f))) BackToTitle();
        GameText.Shadowed(new Rect(0, h * 0.74f, w, h * 0.05f), "やめるときは、このままブラウザのタブを閉じてください",
            GameText.Style(0.024f, new Color(1f, 1f, 1f, 0.65f)));
    }
}
