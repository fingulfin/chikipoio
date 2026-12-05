using UnityEngine;
using System.Collections;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif



namespace LuxURPEssentials.Demo {
 
	public class ExtendedFlycam : MonoBehaviour
	{


	// slightly changed....
	 
		/*
		EXTENDED FLYCAM
			Desi Quintans (CowfaceGames.com), 17 August 2012.
			Based on FlyThrough.js by Slin (http://wiki.unity3d.com/index.php/FlyThrough), 17 May 2011.
	 
		LICENSE
			Free as in speech, and free as in beer.
	 
		FEATURES
			WASD/Arrows:    Movement
			          Q:    Dropp
			          E:    Climb
	                      Shift:    Move faster
	                    Control:    Move slower
	                        End:    Toggle cursor locking to screen (you can also press Ctrl+P to toggle play mode on and off).
		*/
	 
		public float cameraSensitivity = 90;
		public float climbSpeed = 4;
		public float normalMoveSpeed = 10;
		public float slowMoveFactor = 0.25f;
		public float fastMoveFactor = 3;
	 
		private float rotationX = 0.0f;
		private float rotationY = 0.0f;

		private bool isOrtho = false;
		private Camera cam;

		public bool isActive = true;

	//  ------------------------------------------------------------------------------
	//  Input abstraction so the demo works with the Input System package as well as
	//  the legacy Input Manager. ENABLE_INPUT_SYSTEM is also defined in "Both" mode.
	#if ENABLE_INPUT_SYSTEM

	//  Approximates the default sensitivity of the legacy "Mouse X/Y" axes, which
	//  reported scaled pixel deltas. Mouse.delta reports raw pixels, so scale it down.
		const float mouseAxisScale = 0.1f;

		private static bool ToggleActivePressed {
			get { return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame; }
		}
		private static bool FastHeld {
			get { return Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed); }
		}
		private static bool SlowHeld {
			get { return Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed); }
		}
		private static bool DropHeld {
			get { return Keyboard.current != null && Keyboard.current.qKey.isPressed; }
		}
		private static bool ClimbHeld {
			get { return Keyboard.current != null && Keyboard.current.eKey.isPressed; }
		}
		private static Vector2 LookDelta {
			get { return Mouse.current != null ? Mouse.current.delta.ReadValue() * mouseAxisScale : Vector2.zero; }
		}
	//  Digital stand in for the smoothed legacy "Horizontal"/"Vertical" axes.
		private static Vector2 MoveAxis {
			get {
				var k = Keyboard.current;
				if (k == null) return Vector2.zero;
				Vector2 v = Vector2.zero;
				if (k.aKey.isPressed || k.leftArrowKey.isPressed)  v.x -= 1f;
				if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
				if (k.sKey.isPressed || k.downArrowKey.isPressed)  v.y -= 1f;
				if (k.wKey.isPressed || k.upArrowKey.isPressed)    v.y += 1f;
				return v;
			}
		}
	#else
		private static bool ToggleActivePressed { get { return Input.GetKeyDown(KeyCode.Space); } }
		private static bool FastHeld  { get { return Input.GetKey(KeyCode.LeftShift)   || Input.GetKey(KeyCode.RightShift); } }
		private static bool SlowHeld  { get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); } }
		private static bool DropHeld  { get { return Input.GetKey(KeyCode.Q); } }
		private static bool ClimbHeld { get { return Input.GetKey(KeyCode.E); } }
		private static Vector2 LookDelta { get { return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")); } }
		private static Vector2 MoveAxis  { get { return new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical")); } }
	#endif
	//  ------------------------------------------------------------------------------

		void Start () {
			rotationX = transform.eulerAngles.y;
			cam = GetComponent<Camera>();
			if (cam != null) {
				isOrtho = cam.orthographic;
			}
			
		}

	 	void Update ()
		{
			
			if (ToggleActivePressed) {
				isActive = !isActive;
			}
			if (!isActive) {
				return;
			}

			// Cache deltaTime!
			var deltaTime = Time.deltaTime;
			// Cache the input reads as well - they were sampled repeatedly below.
			var look = LookDelta;
			var move = MoveAxis;
			rotationX += look.x * cameraSensitivity * deltaTime;
			rotationY += look.y * cameraSensitivity * deltaTime;
			rotationY = Mathf.Clamp (rotationY, -90, 90);
	 
			var tempRotation = Quaternion.AngleAxis(rotationX, Vector3.up);
			tempRotation *= Quaternion.AngleAxis(rotationY, Vector3.left);
			transform.localRotation = Quaternion.Slerp(transform.localRotation, tempRotation, deltaTime * 6.0f);

			
	 
		 	if (FastHeld)
		 	{
				transform.position += transform.forward * (normalMoveSpeed * fastMoveFactor) * move.y * deltaTime;
				transform.position += transform.right * (normalMoveSpeed * fastMoveFactor) * move.x * deltaTime;
		 	}
		 	else if (SlowHeld)
		 	{
				transform.position += transform.forward * (normalMoveSpeed * slowMoveFactor) * move.y * deltaTime;
				transform.position += transform.right * (normalMoveSpeed * slowMoveFactor) * move.x * deltaTime;
		 	}
		 	else
		 	{
				if(isOrtho) {
					cam.orthographicSize *= (1.0f - move.y * deltaTime);
				}
				else {
					transform.position += transform.forward * normalMoveSpeed * move.y * deltaTime;
				}
				transform.position += transform.right * normalMoveSpeed * move.x * deltaTime;
		 	}

			if (DropHeld)  {transform.position -= transform.up * climbSpeed * deltaTime;}
			if (ClimbHeld) {transform.position += transform.up * climbSpeed * deltaTime;}
		}
	}

}