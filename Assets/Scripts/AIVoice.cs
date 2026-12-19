using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// อ่านข้อความของ AI ออกเสียง: ขอไฟล์เสียงจาก backend (GET /tts) แล้วเล่น
/// APIClient สร้างให้เองตอนรัน ไม่ต้องแปะในซีน
/// ถ้าสร้างเสียงไม่ได้จะแค่ log ไว้ เกมและข้อความบนจอทำงานต่อตามปกติ
/// </summary>
public class AIVoice : MonoBehaviour
{
    const int TimeoutSeconds = 25;

    private AudioSource source;
    private int latestRequest;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // เสียง 2D ได้ยินเท่ากันไม่ว่ายืนตรงไหน
    }

    /// <summary>พูดข้อความใหม่ หยุดเสียงที่พูดค้างอยู่ทันที</summary>
    public void Speak(string baseUrl, string text, float volume)
    {
        int id = ++latestRequest;
        source.Stop();
        if (string.IsNullOrWhiteSpace(text)) return;

        source.volume = volume;
        string url = $"{baseUrl}/tts?text={UnityWebRequest.EscapeURL(text)}";
        StartCoroutine(Download(url, id));
    }

    private IEnumerator Download(string url, int id)
    {
        using (var req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV))
        {
            req.timeout = TimeoutSeconds;
            yield return req.SendWebRequest();

            if (id != latestRequest) yield break; // มีข้อความใหม่กว่าแล้ว ทิ้งเสียงเก่า

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[Voice] สร้างเสียงไม่สำเร็จ: {req.error} | code={req.responseCode}");
                yield break;
            }

            if (source.clip != null) Destroy(source.clip);
            source.clip = DownloadHandlerAudioClip.GetContent(req);
            source.Play();
        }
    }
}
