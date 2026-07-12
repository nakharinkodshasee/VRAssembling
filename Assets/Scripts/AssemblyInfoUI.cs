using UnityEngine;
using TMPro;

/// <summary>
/// แสดงโซนข้อมูล (Unity เติมเอง): กลุ่มปัจจุบัน + เวลา + จำนวนผิด
/// ดึงจาก AssemblyManager มาอัปเดตทุกเฟรม
///
/// setup:
///   - สร้าง World Space Canvas + TextMeshPro 3 อัน (หรืออันเดียวก็ได้)
///   - แปะสคริปต์นี้ไว้ที่ไหนก็ได้ (เช่นบน Canvas)
///   - ลาก Text แต่ละอันมาใส่ช่องใน Inspector
/// </summary>
public class AssemblyInfoUI : MonoBehaviour
{
    [Header("ลาก TextMeshPro มาใส่")]
    public TMP_Text groupText;    // กลุ่มปัจจุบัน + ความคืบหน้า
    public TMP_Text timeText;     // เวลาที่ใช้
    public TMP_Text mistakeText;  // จำนวนครั้งที่ผิด

    void Update()
    {
        var m = AssemblyManager.Instance;
        if (m == null) return;

        // กลุ่มปัจจุบัน + ความคืบหน้า เช่น "ประกอบ: Stand (1/2)"
        if (groupText != null)
        {
            if (m.IsComplete)
            {
                groupText.text = "ประกอบครบแล้ว!";
            }
            else
            {
                string group = m.CurrentGroupId;
                int placed = m.PlacedInCurrentStep;
                int required = m.RequiredInCurrentStep;
                groupText.text = $"ประกอบ: {group} ({placed}/{required})";
            }
        }

        // เวลา เช่น "เวลา: 01:23"
        if (timeText != null)
        {
            float t = m.ElapsedTime;
            int min = Mathf.FloorToInt(t / 60f);
            int sec = Mathf.FloorToInt(t % 60f);
            timeText.text = $"เวลา: {min:00}:{sec:00}";
        }

        // จำนวนผิด เช่น "ผิด: 2 ครั้ง"
        if (mistakeText != null)
        {
            mistakeText.text = $"ผิด: {m.MistakeCount} ครั้ง";
        }
    }
}