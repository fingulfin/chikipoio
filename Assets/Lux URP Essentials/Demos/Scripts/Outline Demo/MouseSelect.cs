using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LuxURPEssentials.Demo {
	public class MouseSelect : MonoBehaviour {
		private Transform selectedTransform;

	//  Input abstraction so the demo works with the Input System package as well as
	//  the legacy Input Manager. ENABLE_INPUT_SYSTEM is also defined in "Both" mode.
	#if ENABLE_INPUT_SYSTEM
		private static bool ClickedThisFrame {
			get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; }
		}
		private static Vector3 PointerPosition {
			get { return Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : Vector3.zero; }
		}
	#else
		private static bool ClickedThisFrame {
			get { return Input.GetMouseButtonDown(0); }
		}
		private static Vector3 PointerPosition {
			get { return Input.mousePosition; }
		}
	#endif

	    void Update() {
		    if (ClickedThisFrame) {

		        RaycastHit hitInfo = new RaycastHit();
		        bool hit = Physics.Raycast(Camera.main.ScreenPointToRay(PointerPosition), out hitInfo);
		        if (hit) {

		            if (selectedTransform != null) {
		             	var tg = selectedTransform.GetComponent<ToggleOutlineSelection>();
		             	if(tg != null) {
		             		tg.Select();
		             	}
		            }

		            if (selectedTransform != hitInfo.transform) {
		            	var tg = hitInfo.transform.GetComponent<ToggleOutlineSelection>();
		            	if(tg != null) {
		             		selectedTransform = hitInfo.transform;
		             		tg.Select();
		             	}
		             	else {
		             		selectedTransform = null;
		             	}
		            }

		            else {
		             	selectedTransform = null;
		            }
		        } 
		    } 
	  	}
	}
}