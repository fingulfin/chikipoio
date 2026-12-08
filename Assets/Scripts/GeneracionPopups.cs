using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Ricimi;
using TMPro;
using UnityEngine.UI;
using MalbersAnimations.Controller;
using MalbersAnimations.InputSystem;

public class GeneracionPopups : MonoBehaviour
{
    public GameObject popupPrefab; // Prefab del popup
    public GameObject popupPrefabWin; // Prefab del popup

public GameObject popupPrefabWinWin;
    public GameObject popupPrefabLose; // Prefab del popup
    [SerializeField] private GameObject frasePrefab;
    public float tiempoEspera = 5f; // Tiempo de espera antes de mostrar el popup
    public float tiempoEsperaPopup = 10f; // Tiempo que el popup permanece visible
    private bool respuestaCorrecta = false;
    private bool respuestaEvaluada;
    private bool popupWinMostrado;
    private bool popupLoseMostrado;
    private bool popupWinWinMostrado;
    private MInputLink inputLink;
    private MAnimal animalController;
    private bool inputLinkWasEnabled;
    private bool animalControllerWasEnabled;
 public TextMeshProUGUI textoAciertosTotales;

    int aciertos = 0;

    public void OcultarYConfinarCursor()
    {
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = false;
    }

    public void MostrarYDesconfinarCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Start()
    {
    
        StartCoroutine(MostrarPopupDespuesDeLaEspera());
         


    }

    IEnumerator MostrarPopupDespuesDeLaEspera()
    {
        yield return new WaitForSeconds(tiempoEspera);

        if (popupPrefab == null)
        {
            Debug.LogError("GeneracionPopups necesita que se asigne popupPrefab.", this);
            yield break;
        }

        var canvasObject = GameObject.Find("CanvasMultis");
        var canvas = canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
        if (canvas == null)
        {
            Debug.LogError("No se encontró un Canvas llamado CanvasMultis en la escena.", this);
            yield break;
        }

        var cuestionario = AdministracionCuestionario.cuestionario;
        if (cuestionario == null || cuestionario.preguntas == null ||
            cuestionario.preguntas.Length == 0)
        {
            Debug.LogError("No hay preguntas disponibles en el cuestionario.", this);
            yield break;
        



     
        }

        var player = GameObject.Find("Player");
        inputLink = player != null ? player.GetComponent<MInputLink>() : null;
        animalController = player != null ? player.GetComponent<MAnimal>() : null;

        if (player == null)
        {
            Debug.LogError("No se encontró un objeto llamado Player en la escena.", this);
        }
        else
        {
            if (inputLink == null)
                Debug.LogError("El objeto Player debe contener el componente MInputLink.", player);
            if (animalController == null)
                Debug.LogError("El objeto Player debe contener el componente Animal Controller.", player);
        }

        for (var preguntaIndex = 0; preguntaIndex < cuestionario.preguntas.Length; preguntaIndex++)
        {
            var pregunta = cuestionario.preguntas[preguntaIndex];
            if (pregunta == null)
            {
                Debug.LogError($"La pregunta {preguntaIndex + 1} del cuestionario no contiene datos.", this);
                yield break;
            }

            var popup = Instantiate(popupPrefab, canvas.transform, false);
            var popupController = popup.GetComponent<Popup>();
            if (popupController == null)
            {
                Debug.LogError("El popup debe contener el componente Popup.", popup);
                Destroy(popup);
                yield break;
            }

            ConfigurarTextosPopup(popup, pregunta, cuestionario.preguntas.Length, preguntaIndex + 1);
            respuestaEvaluada = false;
            popupWinMostrado = false;
            popupLoseMostrado = false;
            ConfigurarBotonCalificar(popup, pregunta);

            inputLinkWasEnabled = inputLink != null && inputLink.enabled;
            animalControllerWasEnabled = animalController != null && animalController.enabled;
            DeshabilitarInputLink_AnimalController();

            popupController.Open();
            MostrarYDesconfinarCursor();

            TextMeshProUGUI timerText = null;
            foreach (var text in popup.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.gameObject.name == "TextoTemporal")
                {
                    timerText = text;
                    break;
                }
            }

            if (timerText == null)
            {
                Debug.LogError("El popup debe contener un objeto TextoTemporal con TextMeshProUGUI.", popup);
            }

            for (var secondsRemaining = (int)tiempoEsperaPopup;
                 secondsRemaining >= 0 && !respuestaEvaluada;
                 secondsRemaining--)
            {
                if (secondsRemaining <= 0)
                {
                    Debug.Log("Tiempo agotado");
                    //Si se agoto el tiempo no se evaluo la respuesta einmediatamente se cierra el popup y se reinicia el nivel
                    //Mostrar antes el popup de perder
                    MostrarPopupLose(popup);
                    StartCoroutine(ReiniciarNivelDespuesDeLaEspera(3.0f));  
                    break;
                }

                if (timerText != null)
                {
                    timerText.text = secondsRemaining.ToString();
                }
                yield return new WaitForSeconds(1f);
            }

            if (!respuestaEvaluada)
                popupController.Close();
            if (!popupWinMostrado && !popupLoseMostrado)
            {
                OcultarYConfinarCursor();
                HabilitarInputLink_AnimalController();
            }
            Debug.Log($"Se cerró el popup de la pregunta {preguntaIndex + 1}. Respuesta correcta: {respuestaCorrecta}");

            if (preguntaIndex < cuestionario.preguntas.Length - 1)
                yield return new WaitForSeconds(10f);
        }
    }

    public void HabilitarInputLink_AnimalController()
    {
        if (inputLink != null)
            inputLink.enabled = inputLinkWasEnabled;
        if (animalController != null)
            animalController.enabled = animalControllerWasEnabled;
    }

    public void DeshabilitarInputLink_AnimalController()
    {
        if (inputLink != null)
            inputLink.enabled = false;
        if (animalController != null)
            animalController.enabled = false;
    }

    private void ConfigurarBotonCalificar(GameObject popup, Pregunta pregunta)
    {
        var popupController = popup.GetComponent<Popup>();
        TextMeshProUGUI textoResultado = null;
        foreach (var text in popup.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.gameObject.name == "TextoAciertos")
            {
                textoResultado = text;
                break;
            }
        }

        if (textoResultado == null)
        {
            Debug.LogError("El popup debe contener un TextMeshProUGUI llamado TextoAciertos.", popup);
            return;
        }

        foreach (var button in popup.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject.name == "BTNCalificar")
            {
                button.interactable = true;
                button.onClick.AddListener(() =>
                {
                    button.interactable = false;

                    var idSeleccionado = ObtenerIdRespuestaSeleccionada(popup, pregunta);
                    if (string.IsNullOrWhiteSpace(pregunta.correctAnswer))
                        Debug.LogError("La pregunta actual no contiene un valor para correctAnswer.", popup);

                     respuestaCorrecta = string.Equals(
                        idSeleccionado,
                        pregunta.correctAnswer,
                        System.StringComparison.Ordinal);
                    textoResultado.text = respuestaCorrecta
                        ? "correcto"
                        : "incorrecto, se reinicia el nivel";
            
                    if (respuestaCorrecta)
                    {
                        aciertos++;
                        //Ajustamos el valor de aciertosActuales en la clase AdministracionCuestionario
                        AdministracionCuestionario.aciertosActuales = aciertos;
                        //Ajustamos el valor del texto textoAciertosTotales aqui
                        textoAciertosTotales.text = $"Preguntas: {AdministracionCuestionario.aciertosTotales} Aciertos: {AdministracionCuestionario.aciertosActuales}";
                        Debug.Log($"Respuestas correctas: {aciertos}");
                        AgregarAciertoATexto(popup);
                        if (aciertos < AdministracionCuestionario.aciertosTotales){
                            MostrarPopupWin(popup);
                        }
                        else
                        {
                            MostrarPopupWinWin(popup);
                            //Reseteamoa aciertos a cero
                            aciertos=0;
                        }
                                
                    }

                  

                    if (!respuestaCorrecta)
                    {
                        MostrarPopupLose(popup);
                        StartCoroutine(ReiniciarNivelDespuesDeLaEspera(3.0f));
                        //Si la pregun ta fue incorrecta reiniciar aciertos a 0
                        aciertos = 0;
                        
                    }
                          respuestaEvaluada = true;
                    popupController.Close();
               


                });
                return;
            }
        }

        Debug.LogError("El popup debe contener un Button llamado BTNCalificar.", popup);
    }

    private void MostrarPopupWin(GameObject popupActual)
    {
        if (popupPrefabWin == null)
        {
            Debug.LogError("GeneracionPopups necesita que se asigne popupPrefabWin.", this);
            return;
        }

        var popupWin = Instantiate(popupPrefabWin, popupActual.transform.parent, false);
        var popupWinController = popupWin.GetComponent<Popup>();
        if (popupWinController == null)
        {
            Debug.LogError("popupPrefabWin debe contener el componente Popup.", popupWin);
            Destroy(popupWin);
            return;
        }

        popupWinController.Open();
        popupWinMostrado = true;
        MostrarYDesconfinarCursor();
        StartCoroutine(CerrarPopupWinDespuesDeLaEspera(popupWinController));
    }
    private void MostrarPopupWinWin(GameObject popupActual)
    {
        if (popupPrefabWinWin == null)
        {
            Debug.LogError("GeneracionPopups necesita que se asigne popupPrefabWinWin.", this);
            return;
        }

        var popupWinWin = Instantiate(popupPrefabWinWin, popupActual.transform.parent, false);
        var popupWinWinController = popupWinWin.GetComponent<Popup>();
        if (popupWinWinController == null)
        {
            Debug.LogError("popupPrefabWinWin debe contener el componente Popup.", popupWinWin);
            Destroy(popupWinWin);
            return;
        }
        MostrarYDesconfinarCursor();
    
        popupWinWinController.Open();
              popupWinMostrado = true;

       // StartCoroutine(CerrarPopupWinWinDespuesDeLaEspera(popupWinWinController));


       //Configuramos el boton enviar del popup de ganar el cuestionario
        foreach (var button in popupWinWin.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject.name == "BTNEnviar")
            {
                button.interactable = true;
                button.onClick.AddListener(() =>
                {
                    button.interactable = false;
                    //Aqui se puede agregar la logica para enviar los resultados del cuestionario
                    Debug.Log("Se enviaron los resultados del cuestionario.");
                    //Cerramos el popup de ganar el cuestionario
                    popupWinWinController.Close();
                    OcultarYConfinarCursor();
                    HabilitarInputLink_AnimalController();
                });
                return;
            }
        }
        // Configuramos el boton BTNReiniciar del popup de ganar el cuestionario
        foreach (var button in popupWinWin.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject.name == "BTNReiniciar")
            {
                button.interactable = true;
                button.onClick.AddListener(() =>
                {
                    button.interactable = false;
                    //Aqui se puede agregar la logica para reiniciar el cuestionario
                    Debug.Log("Se reinició el cuestionario.");
                    //Cerramos el popup de ganar el cuestionario
                    popupWinWinController.Close();
                    OcultarYConfinarCursor();
                    HabilitarInputLink_AnimalController();
                    //Reiniciamos el nivel
                    StartCoroutine(ReiniciarNivelDespuesDeLaEspera(0.5f));
                });
                return;
            }
        }
        //Configuramos el boton BTNSalir del popup de ganar el cuestionario, este boton termina completamente el jeugoy sale de la aplicacion   
        foreach (var button in popupWinWin.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject.name == "BTNSalir")
            {
                button.interactable = true;
                button.onClick.AddListener(() =>
                {
                    button.interactable = false;
                    //Aqui se puede agregar la logica para salir del juego
                    Debug.Log("Se salió del juego.");
                    //Cerramos el popup de ganar el cuestionario
                    popupWinWinController.Close();
                    OcultarYConfinarCursor();
                    HabilitarInputLink_AnimalController();
                    //Salimos de la aplicacion
                    Application.Quit();
                });
                return;
            }
        }

        Debug.LogError("El popup debe contener un Button llamado BTNEnviar.", popupWinWin);
    }

    private void MostrarPopupLose(GameObject popupActual)
    {
        if (popupPrefabLose == null)
        {
            Debug.LogError("GeneracionPopups necesita que se asigne popupPrefabLose.", this);
            return;
        }

        var popupLose = Instantiate(popupPrefabLose, popupActual.transform.parent, false);
        var popupLoseController = popupLose.GetComponent<Popup>();
        if (popupLoseController == null)
        {
            Debug.LogError("popupPrefabLose debe contener el componente Popup.", popupLose);
            Destroy(popupLose);
            return;
        }

        popupLoseController.Open();
        popupLoseMostrado = true;
        MostrarYDesconfinarCursor();
        StartCoroutine(CerrarPopupLoseDespuesDeLaEspera(popupLoseController));
    }

    private IEnumerator CerrarPopupWinDespuesDeLaEspera(Popup popupWinController)
    {
        yield return new WaitForSeconds(3f);

        if (popupWinController != null)
            popupWinController.Close();

        popupWinMostrado = false;
        OcultarYConfinarCursor();
        HabilitarInputLink_AnimalController();
    }

    private IEnumerator CerrarPopupLoseDespuesDeLaEspera(Popup popupLoseController)
    {
        yield return new WaitForSeconds(3f);

        if (popupLoseController != null)
            popupLoseController.Close();

        popupLoseMostrado = false;
        OcultarYConfinarCursor();
        HabilitarInputLink_AnimalController();
    }

    private void AgregarAciertoATexto(GameObject popup)
    {
        foreach (var text in popup.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.gameObject.name == "TextoAciertos")
            {
                text.text += $"<color=blue> Aciertos: {aciertos}</color>";
                return;
            }
        }

        Debug.LogError("El popup debe contener un TextMeshProUGUI llamado TextoAciertos.", popup);
    }

    private string ObtenerIdRespuestaSeleccionada(GameObject popup, Pregunta pregunta)
    {
        foreach (var toggle in popup.GetComponentsInChildren<Toggle>(true))
        {
            if (!toggle.isOn)
                continue;

            var textoSeleccionado = toggle.GetComponentInChildren<TextMeshProUGUI>(true);
            if (textoSeleccionado == null)
            {
                Debug.LogError($"El objeto {toggle.gameObject.name} debe contener un TextMeshProUGUI con el texto de la opción.", toggle);
                return string.Empty;
            }

            if (pregunta.options != null)
            {
                foreach (var opcion in pregunta.options)
                {
                    if (opcion != null && opcion.text == textoSeleccionado.text)
                    {
                        if (string.IsNullOrWhiteSpace(opcion.id))
                            Debug.LogError($"La opción '{opcion.text}' no contiene un valor para id.", toggle);

                        return opcion.id ?? string.Empty;
                    }
                }
            }

            Debug.LogError($"No se encontró una opción asociada al texto seleccionado '{textoSeleccionado.text}'.", toggle);
            return string.Empty;
        }

        return "No se seleccionó ninguna respuesta.";
    }

    private void ConfigurarTextosPopup(GameObject popup, Pregunta pregunta, int cantidadPreguntas, int indicePregunta)
    {
        var preguntaEncontrada = false;
        var textoAciertosEncontrado = false;
        var numeroPreguntaEncontrado = false;
        var opcionesEncontradas = new bool[4];

        foreach (var text in popup.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            switch (text.gameObject.name)
            {
                case "TextoPregunta":
                    text.text = pregunta.question ?? string.Empty;
                    preguntaEncontrada = true;
                    break;
                case "TextoAciertos":
                    text.text = $"Las preguntas de este cuestionario son: {cantidadPreguntas}";
                    textoAciertosEncontrado = true;
                    break;
                case "NumeroPregunta":
                    text.text = "Pregunta " + indicePregunta;
                    numeroPreguntaEncontrado = true;
                    break;
                case "t0":
                case "t1":
                case "t2":
                case "t3":
                    var indice = text.gameObject.name[1] - '0';
                    text.text = ObtenerTextoOpcion(pregunta.options, indice, popup);
                    opcionesEncontradas[indice] = true;
                    break;
            }
        }

        if (!preguntaEncontrada)
            Debug.LogError("El popup debe contener un TextMeshProUGUI llamado TextoPregunta.", popup);

        if (!textoAciertosEncontrado)
            Debug.LogError("El popup debe contener un TextMeshProUGUI llamado TextoAciertos.", popup);

        if (!numeroPreguntaEncontrado)
            Debug.LogError("El popup debe contener un TextMeshProUGUI llamado NumeroPregunta.", popup);

        for (var i = 0; i < opcionesEncontradas.Length; i++)
        {
            if (!opcionesEncontradas[i])
                Debug.LogError($"El popup debe contener un TextMeshProUGUI llamado t{i}.", popup);
        }
    }

    private string ObtenerTextoOpcion(Opcion[] opciones, int indice, GameObject popup)
    {
        if (opciones == null || indice >= opciones.Length)
        {
            Debug.LogError($"La pregunta actual no contiene la opción {indice + 1}.", popup);
            return string.Empty;
        }

        if (opciones[indice] == null)
        {
            Debug.LogError($"La opción {indice + 1} de la pregunta actual no contiene datos.", popup);
            return string.Empty;
        }

        return opciones[indice].text ?? string.Empty;
    }

    private IEnumerator ReiniciarNivelDespuesDeLaEspera(float segundosEspera)
    {
        yield return new WaitForSeconds(segundosEspera);

        var escenaActual = SceneManager.GetActiveScene();
        if (escenaActual.buildIndex < 0)
        {
            Debug.LogError($"La escena {escenaActual.name} no está incluida en Build Settings y no se puede reiniciar.", this);
            yield break;
        }
    

        SceneManager.LoadScene(escenaActual.buildIndex);
    }
}
