using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// จุดเสียบ 1 จุด = 1 ตำแหน่งจริง
/// acceptId: ใส่กลุ่ม (Fan) = รับทั้งกลุ่ม / ใส่ชื่อชิ้น (Stand1) = รับเฉพาะชิ้น
///
/// กันชิ้นเดียวโดนหลายโซน: ปล่อย 1 ครั้ง -> ตัดสินครั้งเดียว
///   1) ถ้ามีโซนที่ acceptId ตรงกับชิ้น -> โซนนั้นจัดการ (คือที่ผู้ใช้ตั้งใจ)
///   2) ถ้าไม่มีโซนตรงเลย (วางผิด) -> โซนที่ใกล้ collider สุดอันเดียวจัดการ (นับผิด 1)
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public class SnapPoint : MonoBehaviour
{
    [Header("จุดนี้รับอะไร: กลุ่ม (Fan) = รับทั้งกลุ่ม / ชื่อชิ้น (Stand1) = เฉพาะชิ้น")]
    public string acceptId;

    [Header("รัศมีตรวจจับ")]
    public float snapRadius = 0.15f;

    [Header("จุดปลายทาง (เว้นว่าง = ตำแหน่ง SnapPoint เอง)")]
    public Transform snapTarget;

    [HideInInspector] public bool isOccupied = false;

    private static readonly List<SnapPoint> allZones = new List<SnapPoint>();

    private SphereCollider col;
    private readonly HashSet<AssemblyPiece> piecesInZone = new HashSet<AssemblyPiece>();

    void Awake()
    {
        col = GetComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = snapRadius;
    }

    void OnEnable()  { if (!allZones.Contains(this)) allZones.Add(this); }
    void OnDisable() { allZones.Remove(this); }

    private Vector3 TargetPos => snapTarget != null ? snapTarget.position : transform.position;
    private Quaternion TargetRot => snapTarget != null ? snapTarget.rotation : transform.rotation;

    bool Accepts(AssemblyPiece p) => (p.groupId == acceptId) || (p.pieceId == acceptId);

    void OnTriggerEnter(Collider other)
    {
        var piece = other.GetComponentInParent<AssemblyPiece>();
        if (piece != null && !piece.isPlaced)
        {
            piecesInZone.Add(piece);
            var grab = piece.GetComponent<XRGrabInteractable>();
            if (grab != null)
            {
                grab.selectExited.RemoveListener(OnReleased);
                grab.selectExited.AddListener(OnReleased);
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        var piece = other.GetComponentInParent<AssemblyPiece>();
        if (piece != null)
        {
            piecesInZone.Remove(piece);
            var grab = piece.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.selectExited.RemoveListener(OnReleased);
        }
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        var piece = args.interactableObject.transform.GetComponentInParent<AssemblyPiece>();
        if (piece == null || piece.isPlaced) return;
        if (!piecesInZone.Contains(piece)) return;

        // เลิกฟังทุกโซน (กันเรียกซ้ำ) — ปล่อย 1 ครั้ง ตัดสินครั้งเดียว
        var grab = piece.GetComponent<XRGrabInteractable>();
        if (grab != null) grab.selectExited.RemoveListener(OnReleased);

        // โซนนี้ควรเป็นตัวจัดการไหม
        if (!ShouldHandle(piece)) return;

        // จัดการ (ถูกหรือผิดก็นับครั้งเดียว)
        bool accepts = Accepts(piece);
        bool correct = AssemblyManager.Instance.ValidatePlacement(
            piece.groupId, piece.pieceId, acceptId, accepts);

        if (correct)
        {
            piece.SnapIntoPlace(TargetPos, TargetRot);
            isOccupied = true;
        }
        else
        {
            piece.RejectPlacement();
        }
    }

    /// <summary>
    /// ในบรรดาโซนที่ชิ้นนี้แตะอยู่ โซนนี้ควรเป็นตัวจัดการไหม
    /// 1) ถ้ามีโซนที่ Accepts ชิ้นนี้ -> โซนนั้นจัดการ (โซนถูก priority)
    /// 2) ถ้าไม่มีเลย -> โซนที่ใกล้ collider สุดจัดการ
    /// </summary>
    private bool ShouldHandle(AssemblyPiece piece)
    {
        // รวมโซนทั้งหมดที่ชิ้นแตะ + ยังว่าง
        var zones = new List<SnapPoint>();
        foreach (var z in allZones)
            if (!z.isOccupied && z.piecesInZone.Contains(piece)) zones.Add(z);

        if (zones.Count == 0) return false;
        if (zones.Count == 1) return zones[0] == this;

        // 1) มีโซนที่ยอมรับชิ้นนี้ไหม
        var accepting = zones.FindAll(z => z.Accepts(piece));
        if (accepting.Count > 0)
        {
            // ถ้ามีหลายโซนที่รับได้ เลือกใกล้ collider สุด
            return ClosestByCollider(accepting, piece) == this;
        }

        // 2) ไม่มีโซนตรงเลย (วางผิด) -> ใกล้ collider สุด
        return ClosestByCollider(zones, piece) == this;
    }

    // หาโซนที่ใกล้ collider ของชิ้นที่สุด
    private static SnapPoint ClosestByCollider(List<SnapPoint> zones, AssemblyPiece piece)
    {
        Collider pc = piece.GetComponentInChildren<Collider>();
        SnapPoint best = null;
        float bestD = float.MaxValue;
        foreach (var z in zones)
        {
            Vector3 refPt = ClosestPointSafe(pc, z.transform.position, piece);
            float d = Vector3.Distance(z.transform.position, refPt);
            if (d < bestD) { bestD = d; best = z; }
        }
        return best;
    }

    // ClosestPoint ที่ปลอดภัย: MeshCollider แบบ non-convex ใช้ ClosestPoint ไม่ได้
    // -> fallback เป็น bounds.ClosestPoint (ใช้ได้กับทุก collider)
    private static Vector3 ClosestPointSafe(Collider col, Vector3 point, AssemblyPiece piece)
    {
        if (col == null) return piece.transform.position;

        bool canUseClosest =
            (col is BoxCollider) || (col is SphereCollider) || (col is CapsuleCollider) ||
            (col is MeshCollider mc && mc.convex);

        if (canUseClosest)
            return col.ClosestPoint(point);

        // fallback: ใช้ bounding box (ใกล้เคียงพอสำหรับเลือกโซน)
        return col.bounds.ClosestPoint(point);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, snapRadius);
        if (snapTarget != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(snapTarget.position, 0.03f);
            Gizmos.DrawLine(transform.position, snapTarget.position);
        }
    }
}