using System;
using System.Collections;
using System.Collections.Generic;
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

    [Header("เวลารอ server ต่อหนึ่งคำขอ (วินาที) กันเกมค้างรอไม่รู้จบเมื่อ server ไม่ตอบ")]
    [Tooltip("ตอนเริ่ม session ครั้งแรก server อาจต้องโหลดโมเดล AI จึงรอได้นานกว่าปกติ")]
    public int requestTimeoutSeconds = 60;

    private AIVoice voice;

    // ระหว่างรอ session ใหม่ (รอ AI เขียนข้อความต้อนรับ) ถ้ามีรายงานผิด/จบเกมเข้ามา ให้เก็บไว้ส่งทีหลัง
    // ไม่ให้ข้อมูลหายเงียบๆ (ส่วนคำขอ "ติดขัด" ไม่เก็บ เพราะเลยเวลาแล้วไม่มีประโยชน์)
    private bool sessionStarting;
    private readonly List<Action> pendingUntilSession = new List<Action>();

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
        CurrentSessionId = -1; // เริ่มรอบใหม่ ไม่ส่งรายงานเข้า session เก่า
        sessionStarting = true;
        pendingUntilSession.Clear();
        StartCoroutine(Post("/sessions", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<StartResp>(json);
            CurrentSessionId = resp.session_id;
            sessionStarting = false;
            Debug.Log($"[API] session started: {resp.session_id}");
            onMessage?.Invoke(resp.message);
            Speak(resp.message);

            // ส่งรายงานที่ค้างระหว่างรอ session
            var queued = pendingUntilSession.ToArray();
            pendingUntilSession.Clear();
            foreach (var action in queued) action();
        }, onFail: () =>
        {
            sessionStarting = false;
            if (pendingUntilSession.Count > 0)
                Debug.LogWarning($"[API] เริ่ม session ไม่สำเร็จ ทิ้งรายงานที่ค้างอยู่ {pendingUntilSession.Count} รายการ");
            pendingUntilSession.Clear();
        }));
    }

    // ถ้ายังไม่มี session: ถ้ากำลังรออยู่ให้เก็บคำขอไว้ส่งทีหลัง (queueIfWaiting) ไม่งั้นทิ้งพร้อม log
    // คืน true = ยังส่งตอนนี้ไม่ได้ (ผู้เรียกต้อง return)
    private bool NotReady(string what, Action retry, bool queueIfWaiting)
    {
        if (CurrentSessionId >= 0) return false;
        if (sessionStarting && queueIfWaiting)
        {
            pendingUntilSession.Add(retry);
            Debug.Log($"[API] ยังไม่มี session เก็บ {what} ไว้ส่งทีหลัง");
        }
        else
        {
            Debug.LogWarning($"[API] ยังไม่มี session ข้าม {what}");
        }
        return true;
    }

    private void ShowAI(string text)
    {
        if (AIText != null) AIText.text = text;
    }

    // ---------------- 2. ผู้ใช้ผิด -> ขอ hint ----------------

    public void ReportMistake(string pieceId, string groupId, string expectedGroup,
        string reason, int mistakeCount, float elapsedTime, Action<string> onHint = null)
    {
        if (!enabled_) return;
        if (NotReady("รายงานความผิดพลาด", () => ReportMistake(pieceId, groupId, expectedGroup,
                reason, mistakeCount, elapsedTime, onHint), true)) return;
        var req = new MistakeReq {
            piece_id = pieceId, group_id = groupId, expected_group = expectedGroup,
            reason = reason, mistake_count = mistakeCount, elapsed_time = elapsedTime
        };
        StartCoroutine(Post($"/sessions/{CurrentSessionId}/mistake", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<HintResp>(json);
            onHint?.Invoke(resp.hint);
            ShowAI(resp.hint);
            Speak(resp.hint);
        }));
    }

    // ---------------- 3. ติดนาน -> ขอความช่วยเหลือ ----------------

    public void ReportStuck(string currentGroup, int placedCount, int requiredCount,
        int idleSeconds, float elapsedTime, Action<string> onHint = null)
    {
        if (!enabled_) return;
        if (NotReady("คำขอคำใบ้ตอนติดขัด", null, false)) return;
        var req = new StuckReq {
            current_group = currentGroup, placed_count = placedCount,
            required_count = requiredCount, idle_seconds = idleSeconds, elapsed_time = elapsedTime
        };
        StartCoroutine(Post($"/sessions/{CurrentSessionId}/stuck", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<HintResp>(json);
            onHint?.Invoke(resp.hint);
            ShowAI(resp.hint);
            Speak(resp.hint);
        }));
    }

    // ---------------- 4. ประกอบครบ -> ขอสรุป ----------------

    public void CompleteSession(float completionTime, int mistakeCount,
        Action<int, string> onResult = null)
    {
        if (!enabled_) return;
        if (NotReady("การสรุปผลจบเกม", () => CompleteSession(completionTime, mistakeCount, onResult), true)) return;
        var req = new CompleteReq { completion_time = completionTime, mistake_count = mistakeCount };
        StartCoroutine(Post($"/sessions/{CurrentSessionId}/complete", JsonUtility.ToJson(req), (json) =>
        {
            var resp = JsonUtility.FromJson<CompleteResp>(json);
            Debug.Log($"[API] จบ - คะแนน {resp.score}");
            onResult?.Invoke(resp.score, resp.feedback);
            ShowAI(resp.feedback);
            Speak(resp.feedback);
        }));
    }

    // ---------------- ตัวส่ง POST กลาง ----------------

    private IEnumerator Post(string path, string json, Action<string> onSuccess, Action onFail = null)
    {
        using (var req = new UnityWebRequest(baseUrl + path, "POST"))
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = Mathf.Max(1, requestTimeoutSeconds);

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
                ShowAI(errMsg);
                onFail?.Invoke();
            }
        }
    }
}