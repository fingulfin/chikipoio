using UnityEngine;
using UnityEngine.UI;
using Ricimi;
using MalbersAnimations.InputSystem;
using MalbersAnimations.Controller;

public class PantallaBienvenida : MonoBehaviour
{
    public GameObject popupStart;
    private MInputLink inputLink;
    private MAnimal animalController;
    private bool inputLinkWasEnabled;
    private bool animalControllerWasEnabled;
    private Popup popupController;

    void Start()
    {
            inputLink = FindObjectOfType<MInputLink>();
            animalController = FindObjectOfType<MAnimal>();
        mostrarPopup();
    

       
    }

    void mostrarPopup()
    {
        MostrarYDesconfinarCursor();
        DeshabilitarInputLink_AnimalController();
        if (popupStart == null)
        {
            Debug.LogError("Se debe asignar popupStart.", this);
            return;
        }

        var canvas = GameObject.Find("CanvasMultis");
        if (canvas == null)
        {
            Debug.LogError("No se encontró un Canvas llamado CanvasMultis en la escena.", this);
            return;
        }

        var popup = Instantiate(popupStart, canvas.transform, false);
        popupController = popup.GetComponent<Popup>();
        if (popupController == null)
        {
            Debug.LogError("El popup debe contener el componente Popup.", popup);
            Destroy(popup);
            return;
        }

        Button botonJugar = null;
        foreach (var button in popup.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject.name == "JUGAR")
            {
                botonJugar = button;
                break;
            }
        }

        if (botonJugar == null)
        {
            Debug.LogError("El popup debe contener un objeto JUGAR con un componente Button.", popup);
            return;
        }

        botonJugar.onClick.AddListener(cerrarPopup);
        popupController.Open();
    }

    public void cerrarPopup()
    {

        if (popupController == null)
        {
            Debug.LogError("No hay un popup abierto para cerrar.", this);
            return;
        }
          HabilitarInputLink_AnimalController();
        OcultarYConfinarCursor();

        popupController.Close();
        popupController = null;

      
    }

    void Update()
    {
    }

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
      public void HabilitarInputLink_AnimalController()
    {
        if (inputLink != null)
            inputLink.enabled = true;
        if (animalController != null)
            animalController.enabled = true;
    }

    public void DeshabilitarInputLink_AnimalController()
    {
        if (inputLink != null)
            inputLink.enabled = false;
        if (animalController != null)
            animalController.enabled = false;
    }
}
