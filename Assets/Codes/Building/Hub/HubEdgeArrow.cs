using UnityEngine;
using UnityEngine.UI;

public sealed class HubEdgeArrow : Graphic
{
    private GameObject overlay;
    private readonly Plane[] planes = new Plane[6];

    public static HubEdgeArrow Create()
    {
        var root = new GameObject("Hub Direction", typeof(Canvas));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;

        var child = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer));
        child.transform.SetParent(root.transform, false);
        var arrow = child.AddComponent<HubEdgeArrow>();
        arrow.overlay = root;
        arrow.raycastTarget = false;
        arrow.enabled = false;
        return arrow;
    }

    public void Dispose() => Destroy(overlay);

    public void Track(Camera cam, Bounds hub)
    {
        if (cam == null)
        {
            enabled = false;
            return;
        }

        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        if (GeometryUtility.TestPlanesAABB(planes, hub))
        {
            enabled = false;
            return;
        }

        Rect view = cam.pixelRect;
        Vector3 projected = cam.WorldToScreenPoint(hub.center);
        Vector2 delta = (Vector2)projected - view.center;
        float size = Mathf.Clamp(view.height / 30f, 24f, 48f);
        Vector2 limits = view.size * 0.5f - Vector2.one * size;
        if (projected.z <= 0 || delta.sqrMagnitude < 0.01f || limits.x <= 0 || limits.y <= 0)
        {
            enabled = false;
            return;
        }

        // Intersect the ray with the inset screen rectangle, preserving its angle.
        float ratio = Mathf.Max(Mathf.Abs(delta.x) / limits.x, Mathf.Abs(delta.y) / limits.y);
        rectTransform.sizeDelta = Vector2.one * size;
        rectTransform.position = view.center + delta / ratio;
        rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        enabled = true;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float size = rectTransform.rect.width;
        DrawPointer(mesh, size, new Color32(20, 27, 35, 235));
        DrawPointer(mesh, size * 0.72f, new Color32(255, 216, 96, 255));
    }

    private static void DrawPointer(VertexHelper mesh, float size, Color32 tint)
    {
        int i = mesh.currentVertCount;
        mesh.AddVert(new Vector3(0.5f, 0) * size, tint, Vector2.zero);
        mesh.AddVert(new Vector3(-0.4f, -0.4f) * size, tint, Vector2.zero);
        mesh.AddVert(new Vector3(-0.22f, 0) * size, tint, Vector2.zero);
        mesh.AddVert(new Vector3(-0.4f, 0.4f) * size, tint, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i, i + 2, i + 3);
    }
}
