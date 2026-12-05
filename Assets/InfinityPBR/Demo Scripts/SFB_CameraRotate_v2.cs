using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SFB_CameraRotate_v2 : MonoBehaviour {

	public Transform target;									// Target for the rotation
	public float targetOffset = 1.0f;							// Vertical offset for the target, often 1.0 for the middle of a 2m tall character
	public float speed = 10.0f;									// Speed of the default rotation

	public float mouseSpeed = -3f;
	private Vector2 lastMousePosition;
	
	// Update is called once per frame
	void Update () {
		if (!GetMouseButton(1))
		{
			transform.RotateAround(target.position + new Vector3(0, 1, 0), Vector3.up,
				speed * Time.deltaTime); // Rotate around the point
		}

		transform.LookAt (target.position + new Vector3 (0, targetOffset, 0));									// Look at the position we want
	}

	private void FixedUpdate()
	{
		if (GetMouseButtonDown(1))
		{
			lastMousePosition = GetMousePosition();
		}

		if (GetMouseButton(1))
		{
			transform.RotateAround(target.position + new Vector3(0, 1, 0), Vector3.up,
				mouseSpeed * (lastMousePosition.x - GetMousePosition().x) * Time.deltaTime);
			lastMousePosition = GetMousePosition();
		}
	}

	private static bool GetMouseButton(int button)
	{
#if ENABLE_INPUT_SYSTEM
		Mouse mouse = Mouse.current;
		if (mouse == null)
		{
			return false;
		}

		if (button == 0) return mouse.leftButton.isPressed;
		if (button == 1) return mouse.rightButton.isPressed;
		if (button == 2) return mouse.middleButton.isPressed;
		return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
		return Input.GetMouseButton(button);
#else
		return false;
#endif
	}

	private static bool GetMouseButtonDown(int button)
	{
#if ENABLE_INPUT_SYSTEM
		Mouse mouse = Mouse.current;
		if (mouse == null)
		{
			return false;
		}

		if (button == 0) return mouse.leftButton.wasPressedThisFrame;
		if (button == 1) return mouse.rightButton.wasPressedThisFrame;
		if (button == 2) return mouse.middleButton.wasPressedThisFrame;
		return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
		return Input.GetMouseButtonDown(button);
#else
		return false;
#endif
	}

	private static Vector2 GetMousePosition()
	{
#if ENABLE_INPUT_SYSTEM
		return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
		return Input.mousePosition;
#else
		return Vector2.zero;
#endif
	}

	/// <summary>
	/// Sets the speed value
	/// </summary>
	/// <param name="newValue">New value.</param>
	public void SetSpeed(float newValue){
		speed = newValue;
	}

}