using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class ControlarFotogramas : MonoBehaviour
{
    public int targetFrameRate = 60;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Application.targetFrameRate = targetFrameRate;
       

        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
        {
            QuitGame();
        }

    }

    // Update is called once per frame
    void Update()
    {
       
        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
        {
            QuitGame();
        }
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
