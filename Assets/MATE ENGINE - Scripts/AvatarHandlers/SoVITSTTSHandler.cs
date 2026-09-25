using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;

/// <summary>
/// GPT-SoVITS TTS handler. Mirrors tts.py synthesize() exactly.
/// AudioClips are cached in memory until application quit.
/// </summary>
public class SoVITSTTSHandler : MonoBehaviour
{
    [Header("Audio")]
    public AudioSource audioSource;

    [Serializable]
    private class TTSPayload
    {
        public string refer_wav_path;
        public string prompt_text;
        public string prompt_language;
        public string text;
        public string text_language;
        public string cut_punc;
        public int top_k;
        public float top_p;
        public float temperature;
    }

    private Coroutine _currentTTS;
    private readonly Dictionary<string, AudioClip> _clipCache = new();
    private readonly Queue<Utterance> _queue = new();

    private struct Utterance
    {
        public string text;
        public AudioClip clip;
        public Action<AudioClip> onClipReady;
        public Action onComplete;
    }

    public bool IsPlaying => _currentTTS != null;

    void Awake()
    {
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
    }

    void OnApplicationQuit()
    {
        foreach (var clip in _clipCache.Values)
            if (clip != null) Destroy(clip);
        _clipCache.Clear();
    }

    /// <summary>Synthesize and play. If something is already speaking the request
    /// is queued and played after it, so a burst of cues plays in order instead of
    /// cutting each other off. Use Stop() for an explicit interrupt.</summary>
    public void Speak(string text, Action<AudioClip> onClipReady = null, Action onComplete = null)
    {
        Enqueue(new Utterance { text = text, onClipReady = onClipReady, onComplete = onComplete });
    }

    /// <summary>Play a cached AudioClip directly without re-synthesizing.</summary>
    public void PlayClip(AudioClip clip, Action onComplete = null)
    {
        if (clip == null) return;
        Enqueue(new Utterance { clip = clip, onComplete = onComplete });
    }

    private void Enqueue(Utterance u)
    {
        if (_currentTTS != null)
        {
            _queue.Enqueue(u);
            return;
        }
        StartUtterance(u);
    }

    private void StartUtterance(Utterance u)
    {
        _currentTTS = (u.clip != null)
            ? StartCoroutine(PlayClipCoroutine(u.clip, u.onComplete))
            : StartCoroutine(SpeakCoroutine(u.text, u.onClipReady, u.onComplete));
    }

    /// <summary>Called when the current utterance finishes; starts the next queued one.</summary>
    private void FinishCurrent()
    {
        _currentTTS = null;
        if (_queue.Count > 0)
            StartUtterance(_queue.Dequeue());
    }

    public void Stop()
    {
        _queue.Clear();
        if (_currentTTS != null)
        {
            StopCoroutine(_currentTTS);
            _currentTTS = null;
        }
        if (audioSource != null) audioSource.Stop();
    }

    private IEnumerator PlayClipCoroutine(AudioClip clip, Action onComplete)
    {
        if (audioSource != null)
        {
            audioSource.clip = clip;
            audioSource.Play();
            yield return new WaitWhile(() => audioSource.isPlaying);
        }
        onComplete?.Invoke();
        FinishCurrent();
    }

    private IEnumerator SpeakCoroutine(string text, Action<AudioClip> onClipReady, Action onComplete)
    {
        var data = SaveLoadHandler.Instance?.data;
        if (data == null || !data.ttsEnabled || string.IsNullOrEmpty(data.ttsApiUrl))
        {
            onComplete?.Invoke();
            FinishCurrent();
            yield break;
        }

        var payload = new TTSPayload
        {
            refer_wav_path = data.ttsRefAudioPath,
            prompt_text = data.ttsPromptText,
            prompt_language = data.ttsPromptLang,
            text = text,
            text_language = data.ttsTextLang,
            cut_punc = data.ttsTextSplitMethod,
            top_k = data.ttsTopK,
            top_p = data.ttsTopP,
            temperature = data.ttsTemperature
        };

        string jsonBody = JsonConvert.SerializeObject(payload);
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);

        using var req = new UnityWebRequest(data.ttsApiUrl, "POST");
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("content-type", "application/json");
        req.timeout = 120;

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError($"[SoVITSTTSHandler] TTS error {req.responseCode}: {req.downloadHandler.text}");
            onComplete?.Invoke();
            FinishCurrent();
            yield break;
        }

        // Save to temp file to load as AudioClip (temp file kept until app quit)
        string tmpPath = Path.Combine(Application.temporaryCachePath, $"tts_{DateTime.Now:yyyyMMdd_HHmmss}.wav");
        File.WriteAllBytes(tmpPath, req.downloadHandler.data);

        string fileUrl = "file://" + tmpPath;
        using var audioReq = UnityWebRequestMultimedia.GetAudioClip(fileUrl, AudioType.WAV);
        ((DownloadHandlerAudioClip)audioReq.downloadHandler).streamAudio = false;
        yield return audioReq.SendWebRequest();

        if (audioReq.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("[SoVITSTTSHandler] Failed to load audio: " + audioReq.error);
            onComplete?.Invoke();
            FinishCurrent();
            yield break;
        }

        AudioClip clip = DownloadHandlerAudioClip.GetContent(audioReq);
        if (clip == null || clip.length <= 0)
        {
            Debug.LogError("[SoVITSTTSHandler] AudioClip is null or empty");
            onComplete?.Invoke();
            FinishCurrent();
            yield break;
        }

        // Notify caller so it can cache the clip
        onClipReady?.Invoke(clip);

        if (audioSource != null)
        {
            audioSource.volume = SaveLoadHandler.Instance?.data.ttsVolume ?? 1f;
            audioSource.clip = clip;
            audioSource.Play();
            yield return new WaitWhile(() => audioSource.isPlaying);
        }

        onComplete?.Invoke();
        FinishCurrent();
    }
}
