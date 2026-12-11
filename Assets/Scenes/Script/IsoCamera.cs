using UnityEngine;

namespace BlockDuel
{
    // กล้อง Orthographic มุมเฉียง หมุนรอบจุดกลางสนาม
    public sealed class IsoCamera
    {
        const float Pitch = 45f;
        const float Distance = 40f;
        const float DegreesPerScreenWidth = 240f;

        public readonly Camera Camera;
        public float Sensitivity = 1f;
        float yaw = 30f;

        public IsoCamera()
        {
            Camera = Camera.main;
            if (Camera == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                Camera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            Camera.orthographic = true;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            Apply();
        }

        public void Rotate(float deltaPixelsX)
        {
            yaw += deltaPixelsX / Screen.width * DegreesPerScreenWidth * Sensitivity;
            Apply();
        }

        public void ResetView()
        {
            yaw = 30f;
            zoom = MinZoom;
            Apply();
        }

        const float MinZoom = 1f;
        const float MaxZoom = 2.5f;
        float zoom = MinZoom;
        Vector3 focus;

        // factor > 1 = ซูมเข้า
        public void ZoomBy(float factor)
        {
            zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom);
            Apply();
        }

        // ตอนซูมเข้า กล้องจะเลื่อนไปหาจุดสนใจ เพื่อให้เห็นกริดฝั่งนั้นครบขึ้น
        public void SetFocus(Vector3 point)
        {
            focus = point;
            Apply();
        }

        public void Apply()
        {
            Quaternion rotation = Quaternion.Euler(Pitch, yaw, 0);
            Vector3 center = Vector3.Lerp(Vector3.zero, focus, Mathf.InverseLerp(MinZoom, 1.5f, zoom));
            Camera.transform.SetPositionAndRotation(center + rotation * new Vector3(0, 0, -Distance), rotation);
            // ที่ซูมต่ำสุดเห็นสนามครบทั้งจอแนวตั้งและแนวนอน
            Camera.orthographicSize = Mathf.Max(13f, 12.5f / Camera.aspect) / zoom;
        }
    }
}
