using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class AdministracionCuestionario : MonoBehaviour
{
    public static Cuestionario cuestionario;
    public TextMeshProUGUI textoAciertosTotales;
    public static int aciertosTotales = 0;
    public static int aciertosActuales = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
     cuestionario = AdminCuestionarios.CuestionarioSeleccionado;

        if (cuestionario == null)
        {
            Debug.LogWarning("No se recibió un cuestionario seleccionado. Se usará el cuestionario local.", this);
            cuestionario = CrearCuestionario();
        }

        if (cuestionario != null)
            CopiarCuestionarioAAlumnoGenerado();

        Debug.Log($"Cuestionario recibido: {cuestionario.titulo}");
        Debug.Log($"Número de preguntas: {cuestionario.preguntas?.Length ?? 0}");
        //Asignar el valor de aciertosTotales al texto del TextMeshProUGUI
        //El numero de aciertos totales el es numero de preguntas en el cuestionario
        aciertosTotales = cuestionario.preguntas?.Length ?? 0;
        if (textoAciertosTotales != null)
        {
            textoAciertosTotales.text = $"Preguntas: {aciertosTotales}";
        }
        else
        {
            Debug.LogWarning("El TextMeshProUGUI 'textoAciertosTotales' no está asignado en el inspector.", this);
        }
    }

    private void CopiarCuestionarioAAlumnoGenerado()
    {
        var alumno = GeneracionAlumno.alumnoGenerado;
        if (alumno == null)
        {
            Debug.LogWarning("No se recibió un alumno generado. Se creará un alumno fake.", this);
            alumno = new GeneracionAlumno.Alumno
            {
                id = "",
                nombre = "fake",
                fecha = "",
                cuestionario = new GeneracionAlumno.Cuestionario
                {
                    titulo = "",
                    terminado = false,
                    preguntas = new List<GeneracionAlumno.Pregunta>()
                }
            };
            GeneracionAlumno.alumnoGenerado = alumno;
        }

        alumno.fecha = DateTime.Now.ToString("dd-MMM-yyyy-HH:mm", CultureInfo.GetCultureInfo("es-ES"));

        if (alumno.cuestionario == null)
            alumno.cuestionario = new GeneracionAlumno.Cuestionario();

        alumno.cuestionario.titulo = cuestionario.titulo;
        alumno.cuestionario.preguntas = new List<GeneracionAlumno.Pregunta>();

        if (cuestionario.preguntas == null)
            return;

        foreach (var pregunta in cuestionario.preguntas)
        {
            alumno.cuestionario.preguntas.Add(new GeneracionAlumno.Pregunta
            {
                titulo = pregunta != null ? pregunta.question : "",
                intentos = 0,
                resuelto = false
            });
        }
       //Imprimimos el Debug.Log el alumno generado con el cuestionario copiado
        Debug.Log("Alumno generado con cuestionario copiado:\n" + JsonUtility.ToJson(alumno, true));
    }

    private Cuestionario CrearCuestionario()
    {
        return new Cuestionario
        {
            id = "6af6527ec6d367d91ca21b0a",
            idmaestro = "rapidclimate@gmail.com",
            titulo = "Examen 1",
            preguntas = new[]
            {/*
                new Pregunta
                {
                    id = "6af26c9336d3804afdcb54f5",
                    idmaestro = "rapidclimate@gmail.com",
                    asignatura = "Ciencias Naturales",
                    grado = "Séptimo",
                    number = 1,
                    type = "multiple_choice",
                    question = "¿Qué hizo Lucas antes de salir de casa?",
                    options = new[]
                    {
                        new Opcion { id = "A", text = "Compró un libro." },
                        new Opcion { id = "B", text = "Preparó su mochila." },
                        new Opcion { id = "C", text = "Desayunó en el parque." },
                        new Opcion { id = "D", text = "Llamó a un amigo." }
                    },
                    correctAnswer = "B",
                    imageUrl = "/url/to/image.png"
                },
                new Pregunta
                {
                    id = "6af3becef9ff66c68881f453",
                    idmaestro = "rapidclimate@gmail.com",
                    asignatura = "Geografía",
                    grado = "Primero",
                    number = 1,
                    type = "multiple_choice",
                    question = "Cual es la capital de Yucatan?",
                    options = new[]
                    {
                        new Opcion { id = "A", text = "Campeche" },
                        new Opcion { id = "B", text = "Cancun" },
                        new Opcion { id = "C", text = "Merida" },
                        new Opcion { id = "D", text = "Tabasco" }
                    },
                    correctAnswer = "C",
                    imageUrl = ""
                },
                */
                new Pregunta
                {
                    id = "6af3bfbcf9ff66c68881f454",
                    idmaestro = "rapidclimate@gmail.com",
                    asignatura = "Geografía",
                    grado = "Primero",
                    number = 1,
                    type = "multiple_choice",
                    question = "Cual es la capital de Sonora",
                    options = new[]
                    {
                        new Opcion { id = "A", text = "Villahermosa" },
                        new Opcion { id = "B", text = "Hermosillo" },
                        new Opcion { id = "C", text = "Durango" },
                        new Opcion { id = "D", text = "Tijuana" }
                    },
                    correctAnswer = "B",
                    imageUrl = ""
                }
            },
            estaActivo = true
        };
    }

    // Update is called once per frame
    void Update()
    {
      
    }

 
}
