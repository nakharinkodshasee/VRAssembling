using UnityEngine;

public class StartButton : MonoBehaviour
{
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject loginPanel;
    //[SerializeField] private GameObject dronePanel;
    //[SerializeField] private GameObject gameplayPanel;

    public void StartApp()
    {
        loginPanel.SetActive(true);
        //dronePanel.SetActive(true);
        //gameplayPanel.SetActive(true);
        startPanel.SetActive(false);

        
    }
}
