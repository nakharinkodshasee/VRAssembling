using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// เมนู Tools > TTS Test สำหรับสร้าง/เปิด scene ทดสอบ TTS
/// ให้ Unity สร้างไฟล์ scene เอง ไม่เขียนไฟล์ .unity ด้วยมือ
/// </summary>
public static class TtsTestSceneBuilder
{
    const string ScenePath = "Assets/TtsTest/TtsTest.unity";

    [MenuItem("Tools/TTS Test/Create or Open Test Scene")]
    static void CreateOrOpen()
    {
        // ถามให้ save ของที่ค้างก่อน กันงานใน scene เดิมหาย
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (File.Exists(ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath);
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.12f, 0.13f, 0.16f);

        new GameObject("TtsTester", typeof(TtsTester));

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[TTS] สร้าง scene ทดสอบที่ {ScenePath} แล้ว กด Play ได้เลย");
    }
}
