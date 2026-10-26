using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

public class StartGameButton : MonoBehaviour
{
    [SerializeField] private GameObject dronePanel;
    [SerializeField] private GameObject gameplayPanel;
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private XRRayInteractor leftXRRayInteractor;
    [SerializeField] private XRRayInteractor rightXRRayInteractor;
    void Start()
    {
        
    }

    void Update()
    {
        
    }

    public void StartGame()
    {
        var c = APIClient.Instance;
        string playerName = inputField.text;
        Debug.Log(playerName);
        if (!string.IsNullOrWhiteSpace(playerName))
        {
            dronePanel.SetActive(true);
        gameplayPanel.SetActive(true);
        loginPanel.SetActive(false);
        leftXRRayInteractor.enabled = false;
        rightXRRayInteractor.enabled = false;

        // เริ่มจับเวลา + reset สถานะ ตอนกด Start จริงๆ
        if (AssemblyManager.Instance != null)
            AssemblyManager.Instance.StartAssembly(playerName);

            APIClient.Instance.StartSession(playerName, (message) =>
            {
            Debug.Log($"[Welcome] {message}");
            c.AIText.text = $"[Welcome] {message}";
            });
        }
        
    }
}
