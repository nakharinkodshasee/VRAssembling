using UnityEngine;

public class StartButton : MonoBehaviour
{
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject dronePanel;
    [SerializeField] private GameObject gameplayPanel;

    public void StartApp()
    {
        dronePanel.SetActive(true);
        gameplayPanel.SetActive(true);
        startPanel.SetActive(false);

        // เริ่มจับเวลา + reset สถานะ ตอนกด Start จริงๆ
        if (AssemblyManager.Instance != null)
            AssemblyManager.Instance.StartAssembly();
    }
}
