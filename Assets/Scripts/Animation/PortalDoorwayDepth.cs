using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Keeps a traveller and its cargo together in front of the doorway while crossing the sill.</summary>
public sealed class PortalDoorwayDepth : MonoBehaviour
{
    private Transform doorway;
    private SortingGroup tower;
    private SortingGroup figure;
    private bool normalEnabled;
    private int normalLayer;
    private int normalOrder;
    private bool inFront;

    public static void Bind(GameObject unit, Transform threshold)
    {
        var tower = threshold.GetComponentInParent<SortingGroup>();
        if (tower == null) return;
        var depth = unit.AddComponent<PortalDoorwayDepth>();
        depth.doorway = threshold;
        depth.tower = tower;
        if (!unit.TryGetComponent(out depth.figure))
        {
            depth.figure = unit.AddComponent<SortingGroup>();
            depth.figure.enabled = false;
        }
        depth.normalEnabled = depth.figure.enabled;
        depth.normalLayer = depth.figure.sortingLayerID;
        depth.normalOrder = depth.figure.sortingOrder;
        depth.LateUpdate();
    }

    private void LateUpdate()
    {
        bool atDoor = false;
        if (doorway != null)
        {
            Vector2 offset = doorway.InverseTransformPoint(transform.position);
            atDoor = offset.sqrMagnitude <= .5f * .5f && offset.y <= .12f;
        }
        if (atDoor == inFront) return;
        inFront = atDoor;
        figure.enabled = atDoor || normalEnabled;
        figure.sortingLayerID = atDoor ? tower.sortingLayerID : normalLayer;
        figure.sortingOrder = atDoor ? tower.sortingOrder + 1 : normalOrder;
    }
}
