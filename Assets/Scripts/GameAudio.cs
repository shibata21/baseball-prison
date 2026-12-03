using System.Collections.Generic;
using UnityEngine;

// All game sound. Clips live in Assets/Resources/Audio (made by Tools/gen_audio.py).
// Creates itself on load; GameDirector calls the static methods below. Master volume is
// AudioListener.volume, set by GameMenu's slider. Everything is paused while the world is
// stopped (title screen, Esc menu), which also means nothing plays before the first click.
public class GameAudio : MonoBehaviour
{
    static GameAudio inst;

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    AudioSource ambience;
    readonly List<AudioSource> pool = new List<AudioSource>();
    int next;

    const int PoolSize = 12;
    const float AmbienceVolume = 0.35f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("GameAudio");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<GameAudio>();
    }

    void Awake()
    {
        foreach (var c in Resources.LoadAll<AudioClip>("Audio")) clips[c.name] = c;
        ambience = gameObject.AddComponent<AudioSource>();
        ambience.clip = Clip("ambience");
        ambience.loop = true;
        ambience.volume = AmbienceVolume;
        ambience.playOnAwake = false;
        if (ambience.clip != null) ambience.Play();
        for (int i = 0; i < PoolSize; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            pool.Add(s);
        }
    }

    void Update()
    {
        AudioListener.pause = Time.timeScale == 0f;
    }

    AudioClip Clip(string name) => clips.TryGetValue(name, out var c) ? c : null;

    void Play(string name, float volume, float pitch = 1f, float delay = 0f)
    {
        var clip = Clip(name);
        if (clip == null || volume <= 0f) return;
        // Prefer a free source; otherwise steal the next one in turn.
        AudioSource src = null;
        int idx = next;
        for (int i = 0; i < pool.Count; i++)
        {
            int k = (next + i) % pool.Count;
            if (!pool[k].isPlaying) { src = pool[k]; idx = k; break; }
        }
        if (src == null) src = pool[idx];
        next = (idx + 1) % pool.Count;
        src.Stop();
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch;
        if (delay > 0f) src.PlayDelayed(delay); else src.Play();
    }

    static string VoiceFor(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (text.StartsWith("1年！")) return "v_ichinen"; // the captain's call to line up
        if (text.Contains("おはようございます")) return "v_ohayou";
        if (text.Contains("こんにちは")) return "v_konnichiwa";
        if (text.Contains("こんばんは")) return "v_konbanwa";
        if (text.Contains("失礼します")) return "v_shitsurei";
        if (text.Contains("押忍")) return "v_osu";
        return null; // seniors' lines and everything else stay text-only
    }

    // Any line shown as a shout. Only the drill's greetings and the captain's "1年！！" are voiced.
    // loud is the same 0..1 level the text size uses, so volume carries the same cue.
    public static void Shout(Transform anchor, string speaker, string text, float loud)
    {
        if (inst == null) return;
        string v = VoiceFor(text);
        if (v == null) return;
        if (anchor == null) // the player
        {
            bool weak = text.Contains("…");
            inst.Play(v, weak ? 0.25f + loud * 0.3f : 1f, weak ? 0.94f : 1f);
            return;
        }
        if (v == "v_ichinen") { inst.Play(v, 1f); return; }
        // Each speaker keeps one voice pitch; the group's replies are spread out a little.
        int h = string.IsNullOrEmpty(speaker) ? 0 : speaker.GetHashCode();
        float pitch = 0.9f + (Mathf.Abs(h % 1000)) / 1000f * 0.22f;
        inst.Play(v, loud * loud, pitch, Random.Range(0f, 0.12f));
    }

    public static void Impact(bool heavy)
    {
        if (inst == null) return;
        inst.Play(heavy ? "punch" : "hit", 1f, Random.Range(0.9f, 1.08f));
    }

    public static void Anger()
    {
        if (inst == null) return;
        inst.Play("anger", 0.9f);
    }

    public static void Judge(bool hit)
    {
        if (inst == null) return;
        inst.Play(hit ? "judge_ok" : "judge_ng", 0.55f);
    }
}
