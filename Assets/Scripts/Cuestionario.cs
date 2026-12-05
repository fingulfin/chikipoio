using System;

[Serializable]
public class Cuestionario
{
    public string id;
    public string idmaestro;
    public string titulo;
    public Pregunta[] preguntas;
    public bool estaActivo;
}

[Serializable]
public class Pregunta
{
    public string id;
    public string idmaestro;
    public string asignatura;
    public string grado;
    public int number;
    public string type;
    public string question;
    public Opcion[] options;
    public string correctAnswer;
    public string imageUrl;
}

[Serializable]
public class Opcion
{
    public string id;
    public string text;
}
