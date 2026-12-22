using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using StarterAssets;

[RequireComponent(typeof(RawImage))]
public class NavigationWindowController :
    MonoBehaviour, IPointerClickHandler
{
    [Header("Navigation")]
    [SerializeField] private Camera navigationCamera;
    [SerializeField] private FloorNavigation floorNavigation;
    [SerializeField] private LayerMask navigationLayers;

    [Header("Player")]
    [SerializeField] private FirstPersonController firstPersonController;
    [SerializeField] private StarterAssetsInputs playerInputs;

    [Header("Window")]
    [SerializeField]
    private Vector2 expandedSize =
        new Vector2(850f, 850f);

    [SerializeField, Min(0.1f)]
    private float animationDuration = 0.4f;

    private RawImage navigationImage;
    private RectTransform windowRect;

    private Vector2 smallPosition;
    private Vector2 smallSize;

    private bool isExpanded;
    private bool isAnimating;

    private bool previousControllerEnabled;
    private bool previousCursorLocked;
    private bool previousCursorInputForLook;

    private CursorLockMode previousLockMode;
    private bool previousCursorVisible;

    private void Start()
    {
        navigationImage = GetComponent<RawImage>();
        windowRect = GetComponent<RectTransform>();

        if (navigationCamera == null ||
            floorNavigation == null ||
            firstPersonController == null ||
            playerInputs == null)
        {
            Debug.LogError(
                "请填写 NavigationWindowController 中的摄像机、导航管理器和人物引用。",
                this
            );

            enabled = false;
            return;
        }

        // 统一锚点，保留小窗当前的屏幕位置和大小。
        Vector3 originalPosition = windowRect.position;
        Vector2 originalSize = windowRect.rect.size;

        windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.sizeDelta = originalSize;
        windowRect.position = originalPosition;

        smallPosition = windowRect.anchoredPosition;
        smallSize = windowRect.sizeDelta;

        navigationImage.raycastTarget = false;

        // 模型点击统一从 Raw Image 转发。
        PhysicsRaycaster raycaster =
            navigationCamera.GetComponent<PhysicsRaycaster>();

        if (raycaster != null)
            raycaster.enabled = false;
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame &&
            !isAnimating)
        {
            if (isExpanded)
                CloseNavigation();
            else
                OpenNavigation();
        }
    }

    private void LateUpdate()
    {
        if (isExpanded || isAnimating)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void OpenNavigation()
    {
        if (!enabled || isExpanded || isAnimating)
            return;

        previousControllerEnabled = firstPersonController.enabled;
        previousCursorLocked = playerInputs.cursorLocked;
        previousCursorInputForLook = playerInputs.cursorInputForLook;
        previousLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        firstPersonController.enabled = false;

        playerInputs.cursorLocked = false;
        playerInputs.cursorInputForLook = false;
        ClearPlayerInput();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        floorNavigation.ShowOverview();

        isExpanded = true;
        windowRect.SetAsFirstSibling();

        StartCoroutine(AnimateWindow(
            Vector2.zero,
            expandedSize,
            false
        ));
    }

    public void CloseNavigation()
    {
        if (!enabled || !isExpanded || isAnimating)
            return;

        floorNavigation.ShowOverview();
        navigationImage.raycastTarget = false;

        StartCoroutine(AnimateWindow(
            smallPosition,
            smallSize,
            true
        ));
    }

    private IEnumerator AnimateWindow(
        Vector2 targetPosition,
        Vector2 targetSize,
        bool closing)
    {
        isAnimating = true;

        Vector2 startPosition = windowRect.anchoredPosition;
        Vector2 startSize = windowRect.sizeDelta;

        float elapsed = 0f;

        while (elapsed < animationDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsed / animationDuration
            );

            float easedProgress =
                Mathf.SmoothStep(0f, 1f, progress);

            windowRect.anchoredPosition = Vector2.Lerp(
                startPosition, targetPosition, easedProgress
            );

            windowRect.sizeDelta = Vector2.Lerp(
                startSize, targetSize, easedProgress
            );

            yield return null;
        }

        windowRect.anchoredPosition = targetPosition;
        windowRect.sizeDelta = targetSize;

        if (closing)
        {
            isExpanded = false;

            ClearPlayerInput();

            playerInputs.cursorLocked = previousCursorLocked;
            playerInputs.cursorInputForLook =
                previousCursorInputForLook;

            firstPersonController.enabled =
                previousControllerEnabled;

            Cursor.lockState = previousLockMode;
            Cursor.visible = previousCursorVisible;
        }
        else
        {
            navigationImage.raycastTarget = true;
        }

        isAnimating = false;
    }

    private void ClearPlayerInput()
    {
        playerInputs.move = Vector2.zero;
        playerInputs.look = Vector2.zero;
        playerInputs.jump = false;
        playerInputs.sprint = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isExpanded ||
            isAnimating ||
            eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                windowRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
        {
            return;
        }

        Rect rect = windowRect.rect;

        float horizontal = Mathf.InverseLerp(
            rect.xMin, rect.xMax, localPoint.x
        );

        float vertical = Mathf.InverseLerp(
            rect.yMin, rect.yMax, localPoint.y
        );

        Rect uv = navigationImage.uvRect;

        Vector3 viewportPoint = new Vector3(
            uv.x + horizontal * uv.width,
            uv.y + vertical * uv.height,
            0f
        );

        Ray ray = navigationCamera.ViewportPointToRay(
            viewportPoint
        );

        float rayDistance =
            navigationCamera.farClipPlane -
            navigationCamera.nearClipPlane;

        if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                rayDistance,
                navigationLayers,
                QueryTriggerInteraction.Ignore))
        {
            ExecuteEvents.ExecuteHierarchy(
                hit.collider.gameObject,
                eventData,
                ExecuteEvents.pointerClickHandler
            );
        }
    }
}