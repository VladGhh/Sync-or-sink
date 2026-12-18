using UnityEngine;
using UnityEngine.SceneManagement;

public class LoseMenu : MonoBehaviour
{
    public string mainMenu = "MainMenu";

    // porneste din nou nivelul in care ai pierdut
    public void Retry()
    {
        SceneManager.LoadScene(SceneTransitionManager.lastLevel);
    }

    public void BackToMenu()
    {
        SceneManager.LoadScene(mainMenu);
    }
}
