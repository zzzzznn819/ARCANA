
using UnityEngine;

public class GrindingDetector : MonoBehaviour
{
    public Transform grindingTip;
    public SphereCollider grindingZone;
    public MortarTrigger mortarTrigger;

    public GameObject groundHerb;
    public GameObject originalHerb;

    [Header("Grinding Settings")]
    public float grindingProgress = 0f;
    public float requiredDistance = 2f;
    public float minStrokeDistance = 0.03f;

    private bool wasInside = false;
    private bool hasLastPosition = false;
    private bool isGrindingComplete = false;

    private float lastX;
    private float strokeDistance = 0f;
    private int strokeDirection = 0;

    void Update()
    {
        if (grindingTip == null || grindingZone == null)
            return;

        Vector3 center = grindingZone.transform.TransformPoint(
            grindingZone.center
        );

        float radius = grindingZone.radius *
            Mathf.Max(
                grindingZone.transform.lossyScale.x,
                grindingZone.transform.lossyScale.y,
                grindingZone.transform.lossyScale.z
            );

        bool isInside = Vector3.Distance(
            grindingTip.position, center
        ) <= radius;

        if (isInside && !wasInside)
            Debug.Log("研磨棒底端進入研磨區！");

        if (!isInside && wasInside)
            Debug.Log("研磨棒底端離開研磨區！");

        // 只有碗內有草藥，才能累積研磨進度
        if (isInside && !isGrindingComplete &&
            mortarTrigger != null && mortarTrigger.hasHerb)
        {
            float currentX = grindingTip.position.x;

            if (hasLastPosition)
            {
                float movement = currentX - lastX;

                if (Mathf.Abs(movement) > 0.001f)
                {
                    int direction = movement > 0 ? 1 : -1;

                    if (strokeDirection == 0)
                        strokeDirection = direction;

                    if (direction == strokeDirection)
                    {
                        strokeDistance += Mathf.Abs(movement);
                    }
                    else
                    {
                        if (strokeDistance >= minStrokeDistance)
                        {
                            grindingProgress += strokeDistance;

                            Debug.Log("研磨進度：" + grindingProgress);

                            if (grindingProgress >= requiredDistance &&
                                !isGrindingComplete)
                            {
                                isGrindingComplete = true;
                                grindingProgress = requiredDistance;

                                Debug.Log("研磨完成！");

                                if (groundHerb != null)
                                    groundHerb.SetActive(true);

                                if (originalHerb != null)
                                    originalHerb.SetActive(false);
                            }
                        }

                        strokeDirection = direction;
                        strokeDistance = Mathf.Abs(movement);
                    }
                }
            }

            lastX = currentX;
            hasLastPosition = true;
        }
        else
        {
            hasLastPosition = false;
            strokeDistance = 0f;
            strokeDirection = 0;
        }

        wasInside = isInside;
    }
}
