using UnityEngine;

namespace Kvartal.Parity
{
    /// <summary>
    /// Перевод поз камеры из Godot в Unity. Соглашения те же, что в tools/unity203/FORMAT.md (#9):
    /// S = diag(1, 1, -1); для игрока Quaternion.Euler(-pitch°, -yaw°, 0); вертикальный FOV.
    /// </summary>
    public static class ParityMath
    {
        public static Vector3 ToUnity(Vector3 godot)
        {
            return new Vector3(godot.x, godot.y, -godot.z);
        }

        public static Vector3 ToUnity(float[] godot)
        {
            return new Vector3(godot[0], godot[1], -godot[2]);
        }

        public static Quaternion PlayerRotation(float yawRad, float pitchRad)
        {
            return Quaternion.Euler(-pitchRad * Mathf.Rad2Deg, -yawRad * Mathf.Rad2Deg, 0f);
        }

        /// <summary>Положение и поворот камеры точки; false, если у точки нет позиции (нужен экспорт из Godot).</summary>
        public static bool TryCameraPose(ParityPoint p, ParityPointsFile file, out Vector3 position, out Quaternion rotation, out float fov)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            fov = file.PlayerFov;
            if (!p.HasPos)
                return false;
            Vector3 pos = ToUnity(p.pos);
            if (p.IsFree)
            {
                if (!p.HasLookAt)
                    return false;
                Vector3 dir = ToUnity(p.look_at) - pos;
                if (dir.sqrMagnitude < 1e-8f)
                    return false;
                position = pos;
                rotation = Quaternion.LookRotation(dir, Vector3.up);
                fov = p.fov > 0f ? p.fov : file.FreeFov;
                return true;
            }
            position = pos + new Vector3(0f, file.EyeHeight, 0f);
            rotation = PlayerRotation(p.yaw, p.pitch);
            fov = file.PlayerFov;
            return true;
        }
    }
}
