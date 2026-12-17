using UnityEngine;

namespace Kvartal.World.Runtime
{
    /// <summary>
    /// Метка импортированного узла мира: путь в сцене Godot, область, группы и простые значения meta.
    /// Остальные порты (двери, ИИ, разрушение) ищут объекты по ней: «все Marker3D группы PoliceStop», «узел School/Gym/Door1».
    /// Заполняется WorldImporter, руками не правится.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldTag : MonoBehaviour
    {
        public string kind;                 // mesh, multimesh, body, light, marker, label
        public string scope;                // district | school
        public string path;                 // путь узла относительно корня сцены Godot («School/Hall/Wall3»)
        public string[] groups = new string[0];
        public string[] metaKeys = new string[0];
        public string[] metaValues = new string[0];       // значения в JSON-записи
        public string[] instanceParamKeys = new string[0];  // instance uniform шейдера (tint, kind…), JSON
        public string[] instanceParamValues = new string[0];
        public int godotLayer;              // исходные битовые маски Godot (для тел)
        public int godotMask;
        public float visibleFrom, visibleTo;  // visibility_range_begin/end, 0 — без предела

        public bool InGroup(string group)
        {
            for (int i = 0; i < groups.Length; i++)
                if (groups[i] == group) return true;
            return false;
        }

        public bool TryGetMeta(string key, out string json)
        {
            for (int i = 0; i < metaKeys.Length; i++)
                if (metaKeys[i] == key) { json = metaValues[i]; return true; }
            json = null;
            return false;
        }
    }
}
