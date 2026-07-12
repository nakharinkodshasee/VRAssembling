using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StartButton : MonoBehaviour
{

    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject DronePanel;
    public void StartApp()
    {
        DronePanel.SetActive(true);
        startPanel.SetActive(false);
    }
}
