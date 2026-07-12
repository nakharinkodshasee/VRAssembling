using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// แปะที่ชิ้นส่วนแต่ละชิ้น
/// - pieceId : ชื่อเฉพาะ (Fan1, Stand2)
/// - groupId : กลุ่ม (Fan, Stand)
/// snap ไปตำแหน่งที่ SnapPoint กำหนด
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(XRGrabInteractable))]
public class AssemblyPiece : MonoBehaviour
{
    [Header("ชื่อเฉพาะของชิ้น (เช่น Fan1, Stand2)")]
    public string pieceId;

    [Header("กลุ่มของชิ้น (เช่น Fan, Stand)")]
    public string groupId;

    [HideInInspector] public bool isPlaced = false;

    private Rigidbody rb;
    private XRGrabInteractable grab;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        if (string.IsNullOrEmpty(pieceId)) pieceId = gameObject.name;
        if (string.IsNullOrEmpty(groupId)) groupId = pieceId;
    }

    public void SnapIntoPlace(Vector3 targetPos, Quaternion targetRot)
    {
        transform.position = targetPos;
        transform.rotation = targetRot;
        rb.isKinematic = true;
        grab.enabled = false;
        isPlaced = true;
    }

    public void RejectPlacement() { }
}