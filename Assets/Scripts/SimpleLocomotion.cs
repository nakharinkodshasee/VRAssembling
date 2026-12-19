using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

/// <summary>
/// เดินด้วยก้านจอยซ้าย (ไปทางที่หน้ามอง) และหมุนตัวด้วยก้านจอยขวา
/// ต่อเข้ากับ XR Origin เองตอนเริ่มเกม ไม่ต้องแปะในซีน
/// - ไม่มีการชนกับสิ่งของ: เดินทะลุกำแพง โต๊ะ และชิ้นส่วนได้ (ยังไม่ใส่ CharacterController)
/// - ถ้าอยากเลิกใช้: ตั้ง Enabled เป็น false หรือลบไฟล์นี้ แล้วทุกอย่างกลับเป็นเหมือนเดิม
/// - ถ้าซีนมีตัวเดินหรือตัวหมุนอยู่แล้ว (แปะเองใน Inspector) ไฟล์นี้จะไม่ทำซ้ำในส่วนนั้น
/// </summary>
public static class SimpleLocomotion
{
    static readonly bool Enabled = true; // false = ปิดทั้งเดินและหมุน

    // เมตรต่อวินาที ค่าที่ XR Toolkit ตั้งไว้คือ 1 (เดินช้าๆ ช่วยลดอาการเมา)
    const float MoveSpeed = 1.5f;

    // false = หมุนทีละขั้น (ปัดก้านซ้าย/ขวาแล้วหมุนทีละ SnapTurnDegrees องศา เมาน้อยกว่า)
    // true  = หมุนต่อเนื่องตามที่เอียงก้าน
    static readonly bool SmoothTurn = false;
    const float SnapTurnDegrees = 45f;
    const float SmoothTurnDegreesPerSecond = 60f;

    // ชื่อ action ใน XRI Default Input Actions
    const string MoveActionName = "XRI LeftHand Locomotion/Move";
    const string SnapTurnActionName = "XRI RightHand Locomotion/Snap Turn";
    const string SmoothTurnActionName = "XRI RightHand Locomotion/Turn";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Setup()
    {
        if (!Enabled) return;

        // ทำกับซีนแรกทันที และทำซ้ำทุกครั้งที่โหลดซีน (เช่นกดปุ่ม Restart ที่โหลดซีนใหม่ ได้ XR Origin ตัวใหม่)
        SceneManager.sceneLoaded -= OnSceneLoaded; // กันสมัครซ้ำตอนปิด Domain Reload ใน Editor
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply(scene);
    }

    // หา component ในซีนที่ระบุเท่านั้น (กันไปเจอตัวเก่าของซีนที่กำลังถูกปิด)
    static T FindIn<T>(Scene scene) where T : Component
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        foreach (var root in scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<T>();
            if (found != null) return found;
        }
        return null;
    }

    static void Apply(Scene scene)
    {
        var origin = FindIn<XROrigin>(scene);
        if (origin == null) return; // ซีนนี้ไม่มี XR Origin (เช่นซีนทดสอบ) ไม่ต้องทำอะไร

        bool addMove = FindIn<ContinuousMoveProviderBase>(scene) == null;
        bool addTurn = FindIn<SnapTurnProviderBase>(scene) == null
                    && FindIn<ContinuousTurnProviderBase>(scene) == null;

        InputAction move = addMove ? FindAction(MoveActionName) : null;
        InputAction turn = addTurn ? FindAction(SmoothTurn ? SmoothTurnActionName : SnapTurnActionName) : null;

        if (addMove && move == null)
            Debug.LogWarning($"[Locomotion] ไม่พบ action '{MoveActionName}' จึงไม่เปิดการเดิน");
        if (addTurn && turn == null)
            Debug.LogWarning("[Locomotion] ไม่พบ action สำหรับหมุนตัว จึงไม่เปิดการหมุน");
        if (move == null && turn == null) return;

        // ปิด object ไว้ก่อนใส่ component แล้วค่อยเปิด เพื่อให้ตั้งค่าเสร็จก่อน Awake/OnEnable ทำงาน
        var holder = new GameObject("Locomotion (auto)");
        holder.SetActive(false);
        holder.transform.SetParent(origin.transform, false);

        var system = FindIn<LocomotionSystem>(scene);
        if (system == null)
        {
            system = holder.AddComponent<LocomotionSystem>();
            system.xrOrigin = origin;
        }

        string enabledParts = "";

        if (move != null)
        {
            move.EnsureEnabled();
            var provider = holder.AddComponent<ActionBasedContinuousMoveProvider>();
            provider.system = system;
            provider.moveSpeed = MoveSpeed;
            provider.leftHandMoveAction = new InputActionProperty(InputActionReference.Create(move));
            enabledParts += "เดิน(ก้านซ้าย) ";
        }

        if (turn != null)
        {
            turn.EnsureEnabled();
            var reference = new InputActionProperty(InputActionReference.Create(turn));
            if (SmoothTurn)
            {
                var provider = holder.AddComponent<ActionBasedContinuousTurnProvider>();
                provider.system = system;
                provider.turnSpeed = SmoothTurnDegreesPerSecond;
                provider.rightHandTurnAction = reference;
            }
            else
            {
                var provider = holder.AddComponent<ActionBasedSnapTurnProvider>();
                provider.system = system;
                provider.turnAmount = SnapTurnDegrees;
                provider.enableTurnAround = false; // ดึงก้านลงแล้วไม่ต้องกลับหลังหัน กันเผลอ
                provider.rightHandSnapTurnAction = reference;
            }
            enabledParts += "หมุน(ก้านขวา)";
        }

        holder.SetActive(true);
        Debug.Log($"[Locomotion] เปิดแล้ว: {enabledParts}");
    }

    static void EnsureEnabled(this InputAction action)
    {
        if (!action.enabled) action.Enable();
    }

    static InputAction FindAction(string name)
    {
        foreach (var manager in Object.FindObjectsOfType<InputActionManager>())
        {
            if (manager.actionAssets == null) continue;
            foreach (var asset in manager.actionAssets)
            {
                var action = asset != null ? asset.FindAction(name) : null;
                if (action != null) return action;
            }
        }
        return null;
    }
}
