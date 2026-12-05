using System;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using Proyecto26;
using UnityEngine.Serialization;
using Michsky.MUIP;

public class AdminCuestionarios : MonoBehaviour
{
    public TMP_InputField inputFieldCorreo;
    public TextMeshProUGUI textoResultado;
    public Cuestionario[] cuestionarios;
    [FormerlySerializedAs("dropdownCuestionarios")]
    public GameObject dropDownCuestionarios;
    public GameObject botonJugar;
    [FormerlySerializedAs("escenaInicia")]
    public string escenaInicial;
    public static Cuestionario CuestionarioSeleccionado { get; private set; }


    private ButtonManager botonJugarManager;

    private void OnEnable()
    {
        if (botonJugar == null)
        {
            Debug.LogError("Asigna el campo botonJugar en el Inspector.", this);
            return;
        }

        botonJugarManager = botonJugar.GetComponentInChildren<ButtonManager>(true);
        if (botonJugarManager == null)
        {
            Debug.LogError("El objeto botonJugar no contiene un componente ButtonManager.", this);
            return;
        }

        botonJugarManager.onClick.AddListener(MostrarCuestionarioSeleccionado);
    }

    private void OnDisable()
    {
        if (botonJugarManager != null)
            botonJugarManager.onClick.RemoveListener(MostrarCuestionarioSeleccionado);

        botonJugarManager = null;
    }

    public void ConsultarMaestro()
    {
        if (textoResultado == null)
        {
            Debug.LogError("Asigna el campo textoResultado en el Inspector.", this);
            return;
        }

        var correo = inputFieldCorreo != null ? inputFieldCorreo.text : null;
        if (string.IsNullOrWhiteSpace(correo))
            correo = "rapidclimate@gmail.com";

var url = "https://java-seguridad-665665536462.europe-west1.run.app/api/public/maestro/" +
                  UnityWebRequest.EscapeURL(correo.Trim());

      //  var url = "http://localhost:8080/api/public/maestro/" +
        //          UnityWebRequest.EscapeURL(correo.Trim());

        textoResultado.text = "Consultando...";
        RestClient.GetArray<Cuestionario>(url, (error, response, resultado) =>
        {
            if (textoResultado == null)
            {
                Debug.LogError("No se puede mostrar el resultado: textoResultado no está asignado.", this);
                return;
            }

            if (error != null)
            {
                var detail = !string.IsNullOrWhiteSpace(error.Response)
                    ? error.Response
                    : error.Message;
                var status = error.StatusCode > 0 ? $" ({error.StatusCode})" : string.Empty;
                textoResultado.text = $"Error{status}: {detail}";
                return;
            }

            if (response == null || resultado == null)
            {
                textoResultado.text = "Error: la respuesta de la API no contiene un arreglo de cuestionarios.";
                return;
            }

            cuestionarios = resultado;
            if (!ActualizarDropDownCuestionarios(out var errorMessage))
            {
                textoResultado.text = errorMessage;
                return;
            }

            var cantidadPreguntas = cuestionarios.Length > 0
                ? cuestionarios[0]?.preguntas?.Length ?? 0
                : 0;
            textoResultado.text = cuestionarios.Length == 0
                ? "No hay cuestionarios."
                : $"Cantidad de preguntas del primer cuestionario: {cantidadPreguntas}";
        });
   
   
    }

    private bool ActualizarDropDownCuestionarios(out string errorMessage)
    {
        if (dropDownCuestionarios == null)
        {
            errorMessage = "Error: asigna el campo dropDownCuestionarios en el Inspector.";
            Debug.LogError(errorMessage, this);
            return false;
        }

        var dropdown = dropDownCuestionarios.GetComponent<CustomDropdown>();
        if (dropdown == null)
        {
            errorMessage = "Error: el objeto dropDownCuestionarios no tiene el componente CustomDropdown.";
            Debug.LogError(errorMessage, this);
            return false;
        }

        dropdown.items.Clear();
        for (var i = 0; i < cuestionarios.Length; i++)
        {
            var titulo = cuestionarios[i]?.titulo;
            dropdown.items.Add(new CustomDropdown.Item
            {
                itemName = string.IsNullOrWhiteSpace(titulo) ? $"Cuestionario {i + 1}" : titulo
            });
        }

        dropdown.selectedItemIndex = 0;
        dropDownCuestionarios.SetActive(cuestionarios.Length > 0);

        if (cuestionarios.Length > 0)
            dropdown.SetupDropdown();

        errorMessage = null;
        //activamos el boton de jugar si hay cuestionarios
        if (botonJugar != null)
            botonJugar.SetActive(cuestionarios.Length > 0);
        return true;
    }

    private void MostrarCuestionarioSeleccionado()
    {
        Debug.Log("Botón 'Jugar' presionado. Mostrando cuestionario seleccionado.");
        if (cuestionarios == null || cuestionarios.Length == 0)
        {
            Debug.LogError("No hay cuestionarios disponibles para mostrar.", this);
            return;
        }

        if (dropDownCuestionarios == null)
        {
            Debug.LogError("Asigna el campo dropDownCuestionarios en el Inspector.", this);
            return;
        }

        var dropdown = dropDownCuestionarios.GetComponent<CustomDropdown>();
        if (dropdown == null || dropdown.selectedItemIndex < 0 ||
            dropdown.selectedItemIndex >= cuestionarios.Length)
        {
            Debug.LogError("No hay un cuestionario válido seleccionado.", this);
            return;
        }

        

        var cuestionario = cuestionarios[dropdown.selectedItemIndex];
        if (cuestionario == null)
        {
            Debug.LogError("El cuestionario seleccionado no contiene datos.", this);
            return;
        }

        var titulo = string.IsNullOrWhiteSpace(cuestionario.titulo)
            ? $"Cuestionario {dropdown.selectedItemIndex + 1}"
            : cuestionario.titulo;
        var cantidadPreguntas = cuestionario.preguntas?.Length ?? 0;
        var descripcion = $"Cuestionario seleccionado: {titulo}\nNúmero de preguntas: {cantidadPreguntas}";
        Debug.Log(descripcion);
        textoResultado.text = descripcion;
        CuestionarioSeleccionado = cuestionario;
        //Navegar a escena
        var navigation = GetComponent<Navigations>();
        if (navigation == null)
            navigation = gameObject.AddComponent<Navigations>();

        navigation.navegar(escenaInicial);
    }
}
