using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// หน้าทดสอบ TTS ใน Editor (ใช้ใน scene TtsTest เท่านั้น ไม่เกี่ยวกับตัวเกม)
/// ต้องรันเซิร์ฟเวอร์ใน D:\tts-test ก่อน
/// </summary>
public class TtsTester : MonoBehaviour
{
    // ใช้ 127.0.0.1 เพราะบน Windows คำว่า localhost อาจลอง IPv6 ก่อนแล้วช้าไปราว 2 วินาที
    public string serverUrl = "http://127.0.0.1:8001";

    static readonly string[] Models = { "makham_paradee", "fastthaig2p" };

    static readonly string[] Samples =
    {
        "สวัสดีครับคุณสมชาย ยินดีต้อนรับสู่การฝึกประกอบโดรนครับ เริ่มจากการประกอบขาตั้ง (Stand) ก่อนนะครับ",
        "ชิ้นนี้วางผิดตำแหน่งครับ ลองสังเกตจุดที่ควรเสียบอีกครั้งครับ",
        "ตอนนี้ต้องประกอบกลุ่มชุดกันสั่น Gimbal แล้วจึงประกอบกล้อง Camera และใบพัด Fan ครับ",
        "ประกอบโดรนสำเร็จแล้วครับ ได้ 70 คะแนน ครั้งหน้าลองสังเกตลำดับการประกอบให้ละเอียดขึ้น จะผิดน้อยลงครับ",
    };

    int modelIndex;
    string customText = "สวัสดีครับ คุณ John ลองพิมพ์ข้อความที่นี่ครับ";
    string status = "เลือกโมเดล แล้วกดประโยคเพื่อฟังเสียง";
    AudioSource voice;
    int requestId;

    void Awake()
    {
        voice = GetComponent<AudioSource>();
        if (voice == null) voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
    }

    public void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        StartCoroutine(SpeakRoutine(text, ++requestId));
    }

    IEnumerator SpeakRoutine(string text, int id)
    {
        voice.Stop();
        string model = Models[modelIndex];
        status = $"กำลังสร้างเสียง ({model}) ...";
        float started = Time.realtimeSinceStartup;
        string url = $"{serverUrl}/tts?model={model}&text={UnityWebRequest.EscapeURL(text)}";

        using (var req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV))
        {
            yield return req.SendWebRequest();
            if (id != requestId) yield break; // มีคำขอใหม่กว่าแล้ว ทิ้งเสียงเก่า

            if (req.result != UnityWebRequest.Result.Success)
            {
                status = $"ล้มเหลว: {req.error} (code={req.responseCode}) เปิดเซิร์ฟเวอร์ TTS แล้วหรือยัง";
                Debug.LogWarning("[TTS] " + status);
                yield break;
            }

            if (voice.clip != null) Destroy(voice.clip);
            voice.clip = DownloadHandlerAudioClip.GetContent(req);
            voice.Play();
            status = $"{model}: รอ {Time.realtimeSinceStartup - started:F2} วิ " +
                     $"(เซิร์ฟสร้างเสียง {req.GetResponseHeader("X-Synth-Seconds")} วิ) " +
                     $"เสียงยาว {voice.clip.length:F1} วิ";
            Debug.Log("[TTS] " + status);
        }
    }

    void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.height / 600f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;

        GUILayout.BeginArea(new Rect(10, 10, width - 20, Screen.height / scale - 20));
        GUILayout.Label("ทดสอบ TTS");
        modelIndex = GUILayout.SelectionGrid(modelIndex, Models, Models.Length);

        GUILayout.Space(10);
        var wrap = new GUIStyle(GUI.skin.button) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
        foreach (var sample in Samples)
            if (GUILayout.Button(sample, wrap)) Speak(sample);

        GUILayout.Space(10);
        customText = GUILayout.TextArea(customText, GUILayout.MinHeight(50));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("พูดข้อความด้านบน")) Speak(customText);
        if (GUILayout.Button("หยุด", GUILayout.Width(100))) { requestId++; voice.Stop(); status = "หยุดแล้ว"; }
        GUILayout.EndHorizontal();

        GUILayout.Space(10);
        GUILayout.Label(status);
        GUILayout.EndArea();
    }
}
