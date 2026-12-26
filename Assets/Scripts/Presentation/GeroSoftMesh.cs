using UnityEngine;
using UnityEngine.UI;

namespace NestPop.Presentation
{
    // Deforms existing transparent textures in the pooled uGUI renderer.
    [AddComponentMenu("")]
    public sealed class GeroSoftMesh : BaseMeshEffect
    {
        private Vector2 origin, axis;
        private Rect region;
        private float length, angle, bend;
        private Vector2 normal;
        private float curvature;

        public void Configure(Vector2 root, Vector2 direction, float span, float degrees, float displacement, Rect sourceRegion)
        {
            Vector2 nextAxis = direction.normalized;
            float nextLength = Mathf.Max(1f, span);
            float nextAngle = degrees * Mathf.Deg2Rad;
            if (enabled && origin == root && axis == nextAxis && length == nextLength
                && angle == nextAngle && bend == displacement && region == sourceRegion)
                return;
            origin = root; axis = nextAxis; length = nextLength;
            angle = nextAngle; bend = displacement; region = sourceRegion;
            normal = new Vector2(-axis.y, axis.x);curvature = angle / length;
            enabled = true;
            graphic.SetVerticesDirty();
        }

        // Circular-arc skinning: cross sections rotate along the bend, with a
        // fixed root and tangent. Geometry beyond the bend follows its tip.
        private Vector2 Deform(Vector2 p)
        {
            Vector2 d = p - origin;
            float along = Vector2.Dot(d, axis);
            if (along <= 0f) return p;
            float s = Mathf.Min(along, length);
            float t = s / length;
            Vector2 q = p;
            if (Mathf.Abs(angle) > .0001f)
            {
                float lateral = Vector2.Dot(d, normal);
                float a = angle * t;
                float sn = Mathf.Sin(a), c = Mathf.Cos(a);
                float k = curvature;
                Vector2 tangent = axis * c + normal * sn;
                Vector2 bentNormal = normal * c - axis * sn;
                q = origin + axis * (sn / k) + normal * ((1f - c) / k)
                    + tangent * (along - s) + bentNormal * lateral;
            }
            // Quadratic shear for the crest. Base position and tangent are fixed.
            q.x += bend * t * t;
            return q;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Rect rect = graphic.rectTransform.rect;
            var raw = graphic as RawImage;
            if (raw == null) return;
            Rect uv = raw.uvRect;
            Color32 tint = graphic.color;
            // Only tessellate the occupied region, with transparent padding.
            int nx = Mathf.Max(2, Mathf.CeilToInt(region.width / 5f));
            int ny = Mathf.Max(2, Mathf.CeilToInt(region.height / 5f));
            vh.Clear();
            for (int y = 0; y <= ny; y++)
            for (int x = 0; x <= nx; x++)
            {
                float sx = region.xMin + region.width * x / nx;
                float sy = region.yMin + region.height * y / ny;
                Vector2 q = Deform(new Vector2(sx, sy));
                float u = (sx - 42f) / 256f, v = (sy - 12f) / 256f;
                float px = (q.x - 42f) / 256f, py = (q.y - 12f) / 256f;
                vh.AddVert(new Vector3(rect.xMin + px * rect.width, rect.yMax - py * rect.height, 0f),
                    tint, new Vector2(uv.x + u * uv.width, uv.y + (1f - v) * uv.height));
            }
            int stride = nx + 1;
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                int i = y * stride + x;
                vh.AddTriangle(i, i + 1, i + stride + 1);
                vh.AddTriangle(i, i + stride + 1, i + stride);
            }
        }
    }
}
