using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GeneracionAlumno : MonoBehaviour
{
    public Button botonPlay;
    [SerializeField] private TMP_InputField textoBotonAlumno;

    void Start()
    {
        if (botonPlay == null)
        {
            Debug.LogError("Se debe asignar botonPlay.", this);
            return;
        }

        botonPlay.interactable = false;

        if (textoBotonAlumno == null)
        {
            Debug.LogError("Se debe asignar textoBotonAlumno.", this);
            return;
        }

        textoBotonAlumno.onValueChanged.AddListener(ActualizarEstadoBoton);
        ActualizarEstadoBoton(textoBotonAlumno.text);
    }

    void OnDestroy()
    {
        if (textoBotonAlumno != null)
            textoBotonAlumno.onValueChanged.RemoveListener(ActualizarEstadoBoton);
    }

    void ActualizarEstadoBoton(string nombre)
    {
        botonPlay.interactable = !string.IsNullOrWhiteSpace(nombre);
    }
}
