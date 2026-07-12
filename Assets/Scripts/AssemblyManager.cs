using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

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

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start() { startTime = Time.time; }

    public AssemblyStep CurrentStep
        => currentStep < assemblySteps.Count ? assemblySteps[currentStep] : null;

    /// <summary>
    /// เช็คว่าชิ้นนี้เสียบถูกไหม
    /// accepts = จุดที่วางรับชิ้นนี้ไหม (SnapPoint เช็คมาแล้ว)
    /// ถูก = จุดรับชิ้นนี้ + ถูกคิวกลุ่ม + ไม่ซ้ำ
    /// </summary>
    public bool ValidatePlacement(string groupId, string pieceId, string acceptId, bool accepts)
    {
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

            if (placedInStep >= step.requiredCount)
            {
                Debug.Log($"➡️ กลุ่ม {step.groupId} เสร็จ! ไปกลุ่มถัดไป");
                currentStep++;
                placedInStep = 0;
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

            string reason;
            if (!notDuplicate)    reason = "เสียบซ้ำ";
            else if (!accepts)    reason = $"วางผิดจุด (จุดนี้รับ {acceptId})";
            else                  reason = $"ผิดคิว (ตอนนี้ต้องกลุ่ม {step.groupId})";

            Debug.Log($"❌ ผิด! {pieceId} - {reason} (ผิดครั้งที่ {mistakeCount})");
            return false;
        }
    }

    public int MistakeCount => mistakeCount;
    public float ElapsedTime => Time.time - startTime;
    public bool IsComplete => currentStep >= assemblySteps.Count;
    public string CurrentGroupId => CurrentStep != null ? CurrentStep.groupId : null;
    public int PlacedInCurrentStep => placedInStep;
    public int RequiredInCurrentStep => CurrentStep != null ? CurrentStep.requiredCount : 0;
}