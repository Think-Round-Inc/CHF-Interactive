using System.Collections;
using UnityEngine;

public class FloorNavigation : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera navigationCamera;

    [Tooltip("三个楼层的完整父对象。")]
    [SerializeField] private Transform[] floors;

    [SerializeField] private GameObject backButton;

    [Header("Floor Selection Colliders")]
    [Tooltip(
        "只放用于选择楼层的整层点击面 Collider。" +
        "不要放 program 区域的 Collider。"
    )]
    [SerializeField] private Collider[] floorSelectionColliders;

    [Header("Program Labels")]
    [Tooltip(
        "放入每层的 ProgramLabels 分组。" +
        "每个分组必须位于对应楼层父对象下面。"
    )]
    [SerializeField] private GameObject[] programLabelRoots;

    [Header("Camera Settings")]
    [SerializeField, Min(0.1f)]
    private float transitionDuration = 0.8f;

    [Tooltip(
        "所有楼层使用相同的正交视图大小。" +
        "数值越大，平面显示越小。"
    )]
    [SerializeField, Min(0.1f)]
    private float floorViewSize = 30f;

    private Vector3 overviewPosition;
    private Quaternion overviewRotation;
    private float overviewSize;

    private Coroutine cameraTransition;
    private bool initialized;

    private void Start()
    {
        Initialize();
    }

    private bool Initialize()
    {
        if (initialized)
            return true;

        if (navigationCamera == null)
        {
            Debug.LogError(
                "FloorNavigation：请指定 Navigation Camera。",
                this
            );

            return false;
        }

        navigationCamera.orthographic = true;

        // 让摄像机宽高比与 Render Texture 一致。
        RenderTexture target = navigationCamera.targetTexture;

        if (target != null && target.height > 0)
        {
            navigationCamera.aspect =
                (float)target.width / target.height;
        }

        // 保存运行开始时的爆炸图摄像机状态。
        overviewPosition = navigationCamera.transform.position;
        overviewRotation = navigationCamera.transform.rotation;
        overviewSize = navigationCamera.orthographicSize;

        SetFloorSelectionEnabled(true);
        ShowProgramLabels(null);

        if (backButton != null)
            backButton.SetActive(false);

        initialized = true;
        return true;
    }

    public void ShowFloor(Transform selectedFloor)
    {
        if (!isActiveAndEnabled || !Initialize())
            return;

        if (selectedFloor == null)
            return;

        if (!IsRegisteredFloor(selectedFloor))
        {
            Debug.LogWarning(
                "FloorNavigation：点击事件指定的楼层不在 Floors 数组中。" +
                "请检查 ShowFloor 的参数和 Floors 引用。",
                selectedFloor
            );

            return;
        }

        if (!TryGetFloorBounds(selectedFloor, out Bounds bounds))
        {
            Debug.LogWarning(
                "FloorNavigation：所选楼层没有可用于定位的模型 Renderer。" +
                "请检查楼层父对象以及模型是否启用。",
                selectedFloor
            );

            return;
        }

        // 只显示选中的楼层。
        foreach (Transform floor in floors)
        {
            if (floor != null)
            {
                floor.gameObject.SetActive(
                    floor == selectedFloor
                );
            }
        }

        // 关闭整层点击面的 Collider，
        // 让射线可以点击下面的 program 区域。
        SetFloorSelectionEnabled(false);

        // 只显示当前楼层的名称。
        ShowProgramLabels(selectedFloor);

        // 目前按楼层位于 XZ 平面、Y 轴朝上处理。
        float distance = Mathf.Max(
            bounds.size.magnitude,
            navigationCamera.nearClipPlane +
            bounds.extents.y +
            1f
        );

        Vector3 targetPosition =
            bounds.center + Vector3.up * distance;

        Quaternion targetRotation =
            Quaternion.Euler(90f, 0f, 0f);

        navigationCamera.farClipPlane = Mathf.Max(
            navigationCamera.farClipPlane,
            distance + bounds.extents.y + 10f
        );

        MoveCamera(
            targetPosition,
            targetRotation,
            floorViewSize
        );

        if (backButton != null)
            backButton.SetActive(true);
    }

    public void ShowOverview()
    {
        if (!isActiveAndEnabled || !Initialize())
            return;

        if (floors != null)
        {
            foreach (Transform floor in floors)
            {
                if (floor != null)
                    floor.gameObject.SetActive(true);
            }
        }

        // 返回爆炸图后恢复楼层选择。
        SetFloorSelectionEnabled(true);

        // 爆炸图中隐藏所有区域名称。
        ShowProgramLabels(null);

        MoveCamera(
            overviewPosition,
            overviewRotation,
            overviewSize
        );

        if (backButton != null)
            backButton.SetActive(false);
    }

    private bool IsRegisteredFloor(Transform selectedFloor)
    {
        if (floors == null)
            return false;

        foreach (Transform floor in floors)
        {
            if (floor == selectedFloor)
                return true;
        }

        return false;
    }

    private bool TryGetFloorBounds(
        Transform selectedFloor,
        out Bounds bounds)
    {
        bounds = new Bounds();
        bool hasBounds = false;

        Renderer[] renderers =
            selectedFloor.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer currentRenderer in renderers)
        {
            if (currentRenderer == null ||
                !currentRenderer.enabled)
            {
                continue;
            }

            // 名称文字不参与楼层范围计算，
            // 避免添加文字后改变摄像机定位。
            if (IsProgramLabel(currentRenderer.transform))
                continue;

            if (!hasBounds)
            {
                bounds = currentRenderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(currentRenderer.bounds);
            }
        }

        return hasBounds;
    }

    private bool IsProgramLabel(Transform candidate)
    {
        if (programLabelRoots == null)
            return false;

        foreach (GameObject labels in programLabelRoots)
        {
            if (labels == null)
                continue;

            Transform labelsTransform = labels.transform;

            if (candidate == labelsTransform ||
                candidate.IsChildOf(labelsTransform))
            {
                return true;
            }
        }

        return false;
    }

    private void ShowProgramLabels(Transform selectedFloor)
    {
        if (programLabelRoots == null)
            return;

        foreach (GameObject labels in programLabelRoots)
        {
            if (labels == null)
                continue;

            bool shouldShow =
                selectedFloor != null &&
                labels.transform.IsChildOf(selectedFloor);

            labels.SetActive(shouldShow);
        }
    }

    private void SetFloorSelectionEnabled(bool value)
    {
        if (floorSelectionColliders == null)
            return;

        foreach (Collider selectionCollider
                 in floorSelectionColliders)
        {
            if (selectionCollider != null)
                selectionCollider.enabled = value;
        }
    }

    private void MoveCamera(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float targetSize)
    {
        if (cameraTransition != null)
            StopCoroutine(cameraTransition);

        cameraTransition = StartCoroutine(
            AnimateCamera(
                targetPosition,
                targetRotation,
                Mathf.Max(targetSize, 0.1f)
            )
        );
    }

    private IEnumerator AnimateCamera(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float targetSize)
    {
        Transform cameraTransform =
            navigationCamera.transform;

        Vector3 startPosition =
            cameraTransform.position;

        Quaternion startRotation =
            cameraTransform.rotation;

        float startSize =
            navigationCamera.orthographicSize;

        float duration =
            Mathf.Max(transitionDuration, 0.1f);

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / duration)
            );

            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    t
                ),
                Quaternion.Slerp(
                    startRotation,
                    targetRotation,
                    t
                )
            );

            navigationCamera.orthographicSize =
                Mathf.Lerp(
                    startSize,
                    targetSize,
                    t
                );

            yield return null;
        }

        cameraTransform.SetPositionAndRotation(
            targetPosition,
            targetRotation
        );

        navigationCamera.orthographicSize = targetSize;
        cameraTransition = null;
    }

    private void OnDisable()
    {
        if (cameraTransition != null)
        {
            StopCoroutine(cameraTransition);
            cameraTransition = null;
        }
    }
}