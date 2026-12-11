using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StationAudio : MonoBehaviour
{
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static AudioSource effects;

    public static void UseEffects(AudioSource source)
    {
        if (source != null)
            effects = source;
    }

    public static void PlayAt(string name, Transform emitter, float volume = 0.42f)
    {
        if (emitter.TryGetComponent(out AudioSource source))
        {
            AudioClip clip = Load(name);
            if (clip != null)
                source.PlayOneShot(clip, Mathf.Min(1f, volume * 1.30f));
            return;
        }

        PlayAt(name, emitter.position, volume);
    }

    private static AudioClip Load(string name)
    {
        if (!clips.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>("StationAudio/" + name);
            clips.Add(name, clip);
        }

        return clip;
    }

    public static void Play(string name, float volume = 0.36f)
    {
        AudioClip clip = Load(name);
        if (clip == null)
            return;

        if (effects == null)
            effects = new GameObject("Station Sound Effects").AddComponent<AudioSource>();

        effects.PlayOneShot(clip, Mathf.Min(1f, volume * 1.30f));
    }

    public static void PlayAt(string name, Vector3 position, float volume = 0.42f)
    {
        AudioClip clip = Load(name);
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, position, Mathf.Min(1f, volume * 1.30f));
    }

    public void SpeakRequest(string slotID)
    {
        var voice = gameObject.AddComponent<AudioSource>();
        voice.volume = 0.82f;
        string[] location = (slotID ?? "").Split('-');
        var lines = new List<string> { "request" };
        if (location.Length == 3 && int.TryParse(location[0], out int shelf) &&
            int.TryParse(location[1], out int level))
        {
            lines.Add("shelf_" + shelf);
            lines.Add("level_" + level);
            lines.Add("side_" + location[2]);
        }

        StartCoroutine(Speak(voice, lines));
    }

    private static IEnumerator Speak(AudioSource voice, List<string> lines)
    {
        foreach (string line in lines)
        {
            AudioClip clip = Load(line);
            if (clip == null)
                continue;

            voice.clip = clip;
            voice.Play();
            while (voice.isPlaying)
                yield return null;
        }
    }
}
