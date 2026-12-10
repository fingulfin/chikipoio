using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GeneracionAlumno : MonoBehaviour
{
    public Button botonPlay;
    [SerializeField] private TMP_InputField textoBotonAlumno;

     public static Alumno alumnoGenerado;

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
        botonPlay.onClick.AddListener(GenerarAlumno);
        ActualizarEstadoBoton(textoBotonAlumno.text);
    }

    void OnDestroy()
    {
        if (textoBotonAlumno != null)
            textoBotonAlumno.onValueChanged.RemoveListener(ActualizarEstadoBoton);

        if (botonPlay != null)
            botonPlay.onClick.RemoveListener(GenerarAlumno);
    }

    void ActualizarEstadoBoton(string nombre)
    {
        botonPlay.interactable = !string.IsNullOrWhiteSpace(nombre);
    }

    void GenerarAlumno()
    {
        alumnoGenerado = new Alumno
        {
            id = "",
            nombre = textoBotonAlumno.text,
            fecha = "",
            cuestionario = new Cuestionario
            {
                titulo = "",
                terminado = false,
                preguntas = new List<Pregunta>()
            }
        };

        Debug.Log("Alumno generado:\n" + JsonUtility.ToJson(alumnoGenerado, true));
    }

    [Serializable]
    public class Alumno
    {
        public string id;
        public string nombre;
        public string fecha;
        public Cuestionario cuestionario;
    }

    [Serializable]
    public class Cuestionario
    {
        public string titulo;
        public bool terminado;
        public List<Pregunta> preguntas;
    }

    [Serializable]
    public class Pregunta
    {
        public string titulo;
        public int intentos;
        public bool resuelto;
    }
}
