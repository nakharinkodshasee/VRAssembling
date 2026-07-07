using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// สมองกลาง: จัดลำดับกลุ่ม + จ่าย "ช่องว่าง (target)" ให้ชิ้นที่มาเสียบ
/// เสียบจุดไหนก็ได้ในกลุ่ม -> ชิ้นไปเติม target ที่ยังว่างตัวถัดไป
/// </summary>
public class AssemblyManager : MonoBehaviour
{
    public static AssemblyManager Instance { get; private set; }

    [System.Serializable]
    public class AssemblyStep
    {
        public string groupId;              // ชื่อกลุ่ม (Stand, Fan, Camera)
        public List<Transform> targets = new List<Transform>();  // ตำแหน่งปลายทางทั้งหมดในกลุ่ม
    }

    [Header("ลำดับการประกอบ (แต่ละกลุ่มมี target list)")]
    public List<AssemblyStep> assemblySteps = new List<AssemblyStep>();

    [Header("สถานะ (ดูเฉยๆ)")]
    [SerializeField] private int currentStep = 0;
    [SerializeField] private int filledInStep = 0;

    private HashSet<string> placedPieceIds = new HashSet<string>();

    [Header("Events")]
    public UnityEvent<string> onCorrectPlacement;
    public UnityEvent<string> onWrongPlacement;
    public UnityEvent onStepComplete;
    public UnityEvent onAssemblyComplete;

    private int mistakeCount = 0;
    private float startTime;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start() { startTime = Time.time; }

    public AssemblyStep CurrentStep
        => currentStep < assemblySteps.Count ? assemblySteps[currentStep] : null;

    /// <summary>
    /// กลุ่มนี้ยังเปิดรับอยู่ไหม (เป็นกลุ่มปัจจุบัน)
    /// </summary>
    public bool IsGroupAcceptingPieces(string groupId)
    {
        var step = CurrentStep;
        return step != null && groupId == step.groupId;
    }

    /// <summary>
    /// เช็ค + จ่ายช่องว่าง (target) ให้ชิ้นที่เสียบถูกกลุ่ม
    /// คืน target ที่ได้ผ่าน out; ถ้าผิดกลุ่ม/เสียบซ้ำ คืน false + target=null
    /// </summary>
    public bool ValidatePlacement(string groupId, string pieceId, out Transform target)
    {
        target = null;
        var step = CurrentStep;
        if (step == null) return false;

        if (groupId == step.groupId && !placedPieceIds.Contains(pieceId))
        {
            // จ่ายช่องว่างถัดไปในกลุ่ม
            target = step.targets[filledInStep];

            placedPieceIds.Add(pieceId);
            filledInStep++;
            onCorrectPlacement?.Invoke(pieceId);
            Debug.Log($"✅ {pieceId} เข้าช่องที่ {filledInStep} (กลุ่ม {step.groupId}: {filledInStep}/{step.targets.Count})");

            if (filledInStep >= step.targets.Count)
            {
                Debug.Log($"➡️ กลุ่ม {step.groupId} เสร็จ! ไปกลุ่มถัดไป");
                currentStep++;
                filledInStep = 0;
                onStepComplete?.Invoke();

                if (currentStep >= assemblySteps.Count)
                {
                    Debug.Log($"🎉 ประกอบครบ! เวลา {Time.time - startTime:F1}s ผิด {mistakeCount} ครั้ง");
                    onAssemblyComplete?.Invoke();
                }
            }
            return true;
        }
        else
        {
            mistakeCount++;
            onWrongPlacement?.Invoke(pieceId);
            Debug.Log($"❌ ผิด! วาง {pieceId} (กลุ่ม {groupId}) แต่ตอนนี้ต้องกลุ่ม {step.groupId} (ผิดครั้งที่ {mistakeCount})");
            return false;
        }
    }

    public int MistakeCount => mistakeCount;
    public float ElapsedTime => Time.time - startTime;
    public bool IsComplete => currentStep >= assemblySteps.Count;
    public string CurrentGroupId => CurrentStep != null ? CurrentStep.groupId : null;
}