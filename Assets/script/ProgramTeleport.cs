using UnityEngine;
using UnityEngine.EventSystems;

public class ProgramTeleport : MonoBehaviour, IPointerClickHandler
{
    [Header("Player")]
    [SerializeField] private Transform playerRoot;

    [Header("Destination")]
    [SerializeField] private Transform destination;

    [Header("Navigation Window")]
    [SerializeField]
    private NavigationWindowController navigationWindow;

    private bool isTeleporting;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        Teleport();
    }

    public void Teleport()
    {
        if (isTeleporting)
            return;

        if (playerRoot == null ||
            destination == null ||
            navigationWindow == null)
        {
            Debug.LogError(
                "ProgramTeleport：请填写 Player Root、Destination 和 Navigation Window。",
                this
            );
            return;
        }

        isTeleporting = true;

        CharacterController controller =
            playerRoot.GetComponent<CharacterController>();

        bool controllerWasEnabled =
            controller != null && controller.enabled;

        // 暂时关闭角色碰撞控制，允许直接改变位置。
        if (controllerWasEnabled)
            controller.enabled = false;

        playerRoot.position = destination.position;

        Physics.SyncTransforms();

        if (controllerWasEnabled)
            controller.enabled = true;

        // 使用现有窗口脚本关闭导航，
        // 恢复人物控制并将导航缩回角落。
        navigationWindow.CloseNavigation();

        isTeleporting = false;
    }
}