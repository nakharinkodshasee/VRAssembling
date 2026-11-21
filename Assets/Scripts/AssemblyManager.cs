using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// สมองกลาง: จัดลำดับกลุ่ม (Stand -> Gimbal -> Camera -> Fan)
/// เช็ค: ชิ้นตรงกับจุดที่วางไหม (accepts) + ถูกคิวกลุ่มไหม + ไม่เสียบซ้ำ
/// </summary>
public class AssemblyManager : MonoBehaviour
{
    public static AssemblyManager Instance { get; private set; }

    [System.Serializable]
    public class AssemblyStep
    {
        public string groupId;
        public int requiredCount = 1;
    }

    [Header("ลำดับการประกอบตามกลุ่ม")]
    public List<AssemblyStep> assemblySteps = new List<AssemblyStep>
    {
        new AssemblyStep { groupId = "Stand",  requiredCount = 2 },
        new AssemblyStep { groupId = "Gimbal", requiredCount = 1 },
        new AssemblyStep { groupId = "Camera", requiredCount = 1 },
        new AssemblyStep { groupId = "Fan",    requiredCount = 4 },
    };

    [Header("สถานะ (ดูเฉยๆ)")]
    [SerializeField] private int currentStep = 0;
    [SerializeField] private int placedInStep = 0;

    private HashSet<string> placedPieceIds = new HashSet<string>();

    [Header("Events")]
    public UnityEvent<string> onCorrectPlacement;
    public UnityEvent<string> onWrongPlacement;
    public UnityEvent onStepComplete;
    public UnityEvent onAssemblyComplete;

    private int mistakeCount = 0;
    private float startTime;

    [SerializeField] GameObject resultPanel;
    [SerializeField] private XRRayInteractor leftXRRayInteractor;
    [SerializeField] private XRRayInteractor rightXRRayInteractor;

    [Header("Sound")]
    [SerializeField] AudioSource sfxSource;
    [SerializeField] AudioClip wrongClip;
    [SerializeField] AudioClip correctClip;
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private bool started = false;
    private bool finished = false;
    private float finishedTime = 0f;

    [Header("Stuck detection")]
    public float stuckThreshold = 20f;   // นิ่งกี่วินาทีถึงเตือน

    private float idleTimer = 0f;
    private bool stuckFired = false;      // กันยิงซ้ำ

    void Start()
    {
        // ยังไม่เริ่มจับเวลา รอกดปุ่ม Start ก่อน
        startTime = Time.time;
    }

    /// <summary>
    /// เรียกจากปุ่ม Start เพื่อเริ่มจับเวลา + reset สถานะ
    /// </summary>
    public void StartAssembly(string playerName)
    {
        PlayerName = playerName;
        started = true;
        finished = false;
        startTime = Time.time;
        currentStep = 0;
        placedInStep = 0;
        mistakeCount = 0;
        placedPieceIds.Clear();
    }

    void Update()
{
    if (!started || finished) return;   // เกมยังไม่เริ่ม/จบแล้ว = ไม่ต้องนับ

    idleTimer += Time.deltaTime;

    if (idleTimer >= stuckThreshold && !stuckFired)
    {
        stuckFired = true;   // ล็อก ยิงครั้งเดียว
        if (APIClient.Instance != null)
            APIClient.Instance.ReportStuck(
                CurrentGroupId,
                PlacedInCurrentStep,
                RequiredInCurrentStep,
                (int)idleTimer,
                ElapsedTime,
                (hint) => Debug.Log($"[AI Stuck] {hint}")
            );
    }
}

private void ResetIdle()
{
    idleTimer = 0f;
    stuckFired = false;
}

    public AssemblyStep CurrentStep
        => currentStep < assemblySteps.Count ? assemblySteps[currentStep] : null;

    /// <summary>
    /// เช็คว่าชิ้นนี้เสียบถูกไหม
    /// accepts = จุดที่วางรับชิ้นนี้ไหม (SnapPoint เช็คมาแล้ว)
    /// ถูก = จุดรับชิ้นนี้ + ถูกคิวกลุ่ม + ไม่ซ้ำ
    /// </summary>
    public bool ValidatePlacement(string groupId, string pieceId, string acceptId, bool accepts)
    {
        ResetIdle();   // ← ผู้เรียนพยายามวางชิ้น = ยังขยับอยู่ ไม่ได้ติด
        
        var step = CurrentStep;
        if (step == null) return false;

        bool rightQueue = (groupId == step.groupId);
        bool notDuplicate = !placedPieceIds.Contains(pieceId);

        if (accepts && rightQueue && notDuplicate)
        {
            placedPieceIds.Add(pieceId);
            placedInStep++;
            onCorrectPlacement?.Invoke(pieceId);
            Debug.Log($"✅ {pieceId} ถูกต้อง (กลุ่ม {step.groupId}: {placedInStep}/{step.requiredCount})");

            if (sfxSource != null && correctClip != null)
            sfxSource.PlayOneShot(correctClip);

            if (placedInStep >= step.requiredCount)
            {
                Debug.Log($"➡️ กลุ่ม {step.groupId} เสร็จ! ไปกลุ่มถัดไป");
                currentStep++;
                placedInStep = 0;
                onStepComplete?.Invoke();

                if (currentStep >= assemblySteps.Count)
                {
                    resultPanel.SetActive(true);
                    leftXRRayInteractor.enabled = true;
                    rightXRRayInteractor.enabled = true;
                    finished = true;
                    finishedTime = Time.time - startTime;   // freeze เวลาไว้
                    Debug.Log($"🎉 ประกอบครบ! เวลา {finishedTime:F1}s ผิด {mistakeCount} ครั้ง");
                    onAssemblyComplete?.Invoke();
                    if (APIClient.Instance != null)
                        APIClient.Instance.CompleteSession(
                        finishedTime, mistakeCount,
                        (score, feedback) => Debug.Log($"[AI] คะแนน {score}: {feedback}"));
                }
            }
            return true;
        }
        else
        {
            mistakeCount++;
            onWrongPlacement?.Invoke(pieceId);

            if (sfxSource != null && wrongClip != null)
            sfxSource.PlayOneShot(wrongClip);

            string reason;
            if (!notDuplicate)    reason = "เสียบซ้ำ";
            else if (!accepts)    reason = $"วางผิดจุด (จุดนี้รับ {acceptId})";
            else                  reason = $"ผิดคิว (ตอนนี้ต้องกลุ่ม {step.groupId})";

            Debug.Log($"❌ ผิด! {pieceId} - {reason} (ผิดครั้งที่ {mistakeCount})");
             if (APIClient.Instance != null)
                APIClient.Instance.ReportMistake(
                    pieceId, groupId, step.groupId, reason,
                    mistakeCount, ElapsedTime,
                    (hint) => Debug.Log($"[AI Hint] {hint}")
                );
            return false;
        }
    }

    public int MistakeCount => mistakeCount;
    public string PlayerName { get; private set; }
    public float ElapsedTime
    {
        get
        {
            if (!started) return 0f;
            if (finished) return finishedTime;   // หยุดเดินตอนประกอบครบ
            return Time.time - startTime;
        }
    }
    public bool IsComplete => currentStep >= assemblySteps.Count;
    public string CurrentGroupId => CurrentStep != null ? CurrentStep.groupId : null;
    public int PlacedInCurrentStep => placedInStep;
    public int RequiredInCurrentStep => CurrentStep != null ? CurrentStep.requiredCount : 0;
}