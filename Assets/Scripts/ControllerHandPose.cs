using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class ControllerHandPose : MonoBehaviour
{
    [SerializeField] private Animator handAnimator;
    [SerializeField] private XRDirectInteractor grabInteractor;
    [SerializeField] private InputAction trigger = new InputAction("Trigger", InputActionType.Value, expectedControlType: "Axis");

    private static readonly int Grip = Animator.StringToHash("Grip");
    private static readonly int Trigger = Animator.StringToHash("Trigger");

    private void OnEnable() => trigger.Enable();

    private void OnDisable()
    {
        trigger.Disable();
        if (handAnimator != null)
        {
            handAnimator.SetFloat(Grip, 0f);
            handAnimator.SetFloat(Trigger, 0f);
        }
    }

    private void Update()
    {
        handAnimator.SetFloat(Grip, grabInteractor.hasSelection ? 1f : grabInteractor.selectInput.ReadValue());
        handAnimator.SetFloat(Trigger, trigger.ReadValue<float>());
    }
}
