using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Navigations : MonoBehaviour
{
    private static GameObject loadingScreen;
    private bool isLoading;

    public void navegar(string nombreEscena)
    {
        if (isLoading)
            return;

        if (string.IsNullOrWhiteSpace(nombreEscena))
        {
            Debug.LogError("El nombre de la escena no puede estar vacío.", this);
            return;
        }

        if (!IsSceneInBuildSettings(nombreEscena))
        {
            Debug.LogError($"La escena '{nombreEscena}' no está incluida en Build Settings.", this);
            return;
        }

        StartCoroutine(LoadScene(nombreEscena));
    }

    private IEnumerator LoadScene(string nombreEscena)
    {
        isLoading = true;
        var screen = CreateLoadingScreen();
        SceneManager.sceneLoaded += HideLoadingScreen;

        yield return null;

        var loadOperation = SceneManager.LoadSceneAsync(nombreEscena, LoadSceneMode.Single);
        if (loadOperation == null)
        {
            SceneManager.sceneLoaded -= HideLoadingScreen;
            screen.SetActive(false);
            isLoading = false;
            Debug.LogError($"No se pudo iniciar la carga de la escena '{nombreEscena}'.", this);
            yield break;
        }

        while (!loadOperation.isDone)
            yield return null;
    }

    private static void HideLoadingScreen(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= HideLoadingScreen;
        if (loadingScreen != null)
            loadingScreen.SetActive(false);
    }

    private static bool IsSceneInBuildSettings(string nombreEscena)
    {
        for (var i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            var scenePath = SceneUtility.GetScenePathByBuildIndex(i);
            if (Path.GetFileNameWithoutExtension(scenePath) == nombreEscena)
                return true;
        }

        return false;
    }

    private static GameObject CreateLoadingScreen()
    {
        if (loadingScreen != null)
        {
            loadingScreen.SetActive(true);
            return loadingScreen;
        }

        var canvasObject = new GameObject("PantallaCarga", typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(canvasObject);
        loadingScreen = canvasObject;

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var backgroundObject = new GameObject("Fondo", typeof(RectTransform), typeof(Image));
        backgroundObject.transform.SetParent(canvasObject.transform, false);
        var backgroundRect = backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;

        var background = backgroundObject.GetComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.65f);
        background.raycastTarget = false;

        var messageObject = new GameObject("Mensaje", typeof(RectTransform), typeof(Text));
        messageObject.transform.SetParent(canvasObject.transform, false);
        var messageRect = messageObject.GetComponent<RectTransform>();
        messageRect.anchorMin = Vector2.zero;
        messageRect.anchorMax = Vector2.one;
        messageRect.offsetMin = Vector2.zero;
        messageRect.offsetMax = Vector2.zero;

        var message = messageObject.GetComponent<Text>();
        message.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        message.fontSize = 48;
        message.fontStyle = FontStyle.Bold;
        message.alignment = TextAnchor.MiddleCenter;
        message.color = Color.white;
        message.text = "Cargando Juego";
        message.raycastTarget = false;

        return canvasObject;
    }
}
