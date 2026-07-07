using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// แปะที่ชิ้นส่วนแต่ละชิ้น (Camera, Gimbal, Stand1, Fan1 ฯลฯ)
/// - pieceId : ชื่อเฉพาะของชิ้น (เช่น Fan1, Stand2) ไว้ debug/ระบุตัว
/// - groupId : กลุ่มของชิ้น (เช่น Fan, Stand) ชิ้นในกลุ่มเดียวกันสลับเสียบจุดกันได้
///   ถ้าเว้นว่าง groupId จะใช้ค่าเดียวกับ pieceId (คือเป็นชิ้นเดี่ยว)
/// ต้องมี Rigidbody + Collider + XRGrabInteractable อยู่แล้ว
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(XRGrabInteractable))]
public class AssemblyPiece : MonoBehaviour
{
    [Header("ชื่อเฉพาะของชิ้น (เช่น Fan1, Stand2)")]
    public string pieceId;

    [Header("กลุ่มของชิ้น (เช่น Fan, Stand) - ในกลุ่มสลับเสียบจุดกันได้")]
    [Tooltip("ถ้าเว้นว่าง จะใช้ค่าเดียวกับ pieceId (เป็นชิ้นเดี่ยว)")]
    public string groupId;

    [HideInInspector] public bool isPlaced = false;

    private Rigidbody rb;
    private XRGrabInteractable grab;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();

        if (string.IsNullOrEmpty(pieceId))
            pieceId = gameObject.name;

        // ถ้าไม่ตั้ง groupId ให้ถือว่าเป็นชิ้นเดี่ยว (group = ตัวเอง)
        if (string.IsNullOrEmpty(groupId))
            groupId = pieceId;
    }

    /// <summary>
    /// snap ไปตำแหน่งที่ SnapPoint กำหนด
    /// </summary>
    public void SnapIntoPlace(Vector3 targetPos, Quaternion targetRot)
    {
        transform.position = targetPos;
        transform.rotation = targetRot;

        rb.isKinematic = true;
        grab.enabled = false;
        isPlaced = true;
    }

    public void RejectPlacement()
    {
        // ปล่อยให้ผู้ใช้หยิบใหม่
    }
}