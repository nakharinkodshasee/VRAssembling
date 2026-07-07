using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// โซนรับของกลุ่ม (เสียบจุดไหนก็ได้ในกลุ่ม)
/// พอปล่อยชิ้นถูกกลุ่ม -> ขอ target ช่องว่างจาก Manager แล้ว snap ไปที่นั่น
/// ไม่ล็อกตัวเอง -> จุดเดียวรับได้เรื่อยๆ จนกว่ากลุ่มจะครบ
///
/// setup: วาง SnapPoint ตรงบริเวณที่ผู้ใช้จะเอาชิ้นกลุ่มนี้มาวาง
/// ตั้ง targetGroupId ให้ตรงกลุ่ม (target ตำแหน่งจริงไปตั้งใน AssemblyManager)
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public class SnapPoint : MonoBehaviour
{
    [Header("จุดนี้รับกลุ่มไหน (Fan, Stand, Camera, Gimbal)")]
    public string targetGroupId;

    [Header("รัศมีตรวจจับ")]
    public float snapRadius = 0.15f;

    private SphereCollider col;
    private AssemblyPiece pieceInRange;

    void Awake()
    {
        col = GetComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = snapRadius;
    }

    void OnTriggerEnter(Collider other)
    {
        var piece = other.GetComponent<AssemblyPiece>();
        if (piece != null && piece.groupId == targetGroupId && !piece.isPlaced)
        {
            // รับเฉพาะเมื่อกลุ่มนี้ยังเปิดรับอยู่
            if (!AssemblyManager.Instance.IsGroupAcceptingPieces(piece.groupId)) return;

            pieceInRange = piece;
            var grab = piece.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.selectExited.AddListener(OnReleased);
        }
    }

    void OnTriggerExit(Collider other)
    {
        var piece = other.GetComponent<AssemblyPiece>();
        if (piece != null && piece == pieceInRange)
        {
            var grab = piece.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.selectExited.RemoveListener(OnReleased);
            pieceInRange = null;
        }
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        if (pieceInRange == null) return;

        Transform target;
        bool correct = AssemblyManager.Instance.ValidatePlacement(
            pieceInRange.groupId, pieceInRange.pieceId, out target);

        if (correct && target != null)
            pieceInRange.SnapIntoPlace(target.position, target.rotation);
        else
            pieceInRange.RejectPlacement();

        var grab = pieceInRange.GetComponent<XRGrabInteractable>();
        if (grab != null) grab.selectExited.RemoveListener(OnReleased);
        pieceInRange = null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, snapRadius);
    }
}