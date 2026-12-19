using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// สะพานเชื่อม Unity -> Backend (FastAPI)
/// ยิง event เฉพาะเหตุการณ์สำคัญ แบบ async (ไม่บล็อกเกม)
/// รับ response กลับผ่าน callback เพื่อเอาข้อความ AI ไปแสดง
///
/// setup: แปะบน GameObject เปล่าในซีน + ตั้ง baseUrl
/// </summary>
public class APIClient : MonoBehaviour
{
    public TMP_Text AIText;

    public static APIClient Instance { get; private set; }

    [Header("Backend URL")]
    [Tooltip("Editor: http://localhost:8000 / PICO: http://<IP เครื่อง>:8000")]
    public string baseUrl = "http://localhost:8000";

    [Header("เปิด/ปิดการเชื่อม backend (ปิด = เล่นได้โดยไม่ต้องมี server)")]
    public bool enabled_ = true;

    [Header("เสียงพูดของ AI")]
    public bool speakAI = true;
    [Range(0f, 1f)] public float voiceVolume = 1f;

    // session ปัจจุบัน (ได้จาก /sessions)
    public int CurrentSessionId { get; private set; } = -1;

    private AIVoice voice;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        voice = gameObject.AddComponent<AIVoice>();
    }

    // อ่านเฉพาะข้อความจาก AI (ข้อความ error ใน Post ไม่ต้องอ่าน)
    private void Speak(string text)
    {
        if (speakAI) voice.Speak(baseUrl, text, voiceVolume);
    }

    // ---------------- โครงสร้าง request/response ----------------

    [Serializable] class StartReq { public string player_name; }
    [Serializable] class StartResp { public int session_id; public string message; }

    [Serializable] class MistakeReq {
        public string piece_id, group_id, expected_group, reason;
        public int mistake_count; public float elapsed_time;
    }
    [Serializable] class HintResp { public string hint; }

    [Serializable] class StuckReq {
        public string current_group;
        public int placed_count, required_count, idle_seconds;
        public float elapsed_time;
    }

    [Serializable] class CompleteReq { public float completion_time; public int mistake_count; }
    [Serializable] class CompleteResp { public int score; public string feedback; }

    // ---------------- 1. เริ่ม session ----------------

    public void StartSession(string playerName, Action<string> onMessage = null)
    {
        if (!enabled_) return;
        var req = new StartReq { player_name = playerName };
        StartCoroutine(Post("/sessions", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<StartResp>(json);
            CurrentSessionId = resp.session_id;
            Debug.Log($"[API] session started: {resp.session_id}");
            onMessage?.Invoke(resp.message);
            Speak(resp.message);
        }));
    }

    // ---------------- 2. ผู้ใช้ผิด -> ขอ hint ----------------

    public void ReportMistake(string pieceId, string groupId, string expectedGroup,
        string reason, int mistakeCount, float elapsedTime, Action<string> onHint = null)
    {
        if (!enabled_ || CurrentSessionId < 0) return;
        var req = new MistakeReq {
            piece_id = pieceId, group_id = groupId, expected_group = expectedGroup,
            reason = reason, mistake_count = mistakeCount, elapsed_time = elapsedTime
        };
        StartCoroutine(Post($"/sessions/{CurrentSessionId}/mistake", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<HintResp>(json);
            onHint?.Invoke(resp.hint);
            AIText.text = resp.hint;
            Speak(resp.hint);
        }));
    }

    // ---------------- 3. ติดนาน -> ขอความช่วยเหลือ ----------------

    public void ReportStuck(string currentGroup, int placedCount, int requiredCount,
        int idleSeconds, float elapsedTime, Action<string> onHint = null)
    {
        if (!enabled_ || CurrentSessionId < 0) return;
        var req = new StuckReq {
            current_group = currentGroup, placed_count = placedCount,
            required_count = requiredCount, idle_seconds = idleSeconds, elapsed_time = elapsedTime
        };
        StartCoroutine(Post($"/sessions/{CurrentSessionId}/stuck", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<HintResp>(json);
            onHint?.Invoke(resp.hint);
            AIText.text = resp.hint;
            Speak(resp.hint);
        }));
    }

    // ---------------- 4. ประกอบครบ -> ขอสรุป ----------------

    public void CompleteSession(float completionTime, int mistakeCount,
        Action<int, string> onResult = null)
    {
        if (!enabled_ || CurrentSessionId < 0) return;
        var req = new CompleteReq { completion_time = completionTime, mistake_count = mistakeCount };
        StartCoroutine(Post($"/sessions/{CurrentSessionId}/complete", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<CompleteResp>(json);
            Debug.Log($"[API] จบ - คะแนน {resp.score}");
            onResult?.Invoke(resp.score, resp.feedback);
            AIText.text = resp.feedback;
            Speak(resp.feedback);
        }));
    }

    // ---------------- ตัวส่ง POST กลาง ----------------

    private IEnumerator Post(string path, string json, Action<string> onSuccess)
    {
        using (var req = new UnityWebRequest(baseUrl + path, "POST"))
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                onSuccess?.Invoke(req.downloadHandler.text);
            }
            else
            {
                // ไม่ให้เกมพัง แค่ log — เกมยังเล่นต่อได้แม้ server ล่ม
                string errMsg = $"[API] {path} ล้มเหลว ({req.result}): {req.error} | code={req.responseCode} | url={req.url}";
                Debug.LogWarning(errMsg);
                // DEBUG ชั่วคราว: โชว์ error บนจอในแว่นเลย เพื่อ debug โดยไม่ต้องใช้ adb
                // ลบทิ้งได้เมื่อแก้ปัญหาเสร็จแล้ว
                if (AIText != null) AIText.text = errMsg;
            }
        }
    }
}