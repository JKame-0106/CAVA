using System;
using System.IO;
using UnityEngine;

namespace CavaDiorama.Editor
{
    [Serializable]
    public class CavaGeometrySpec
    {
        public string version;
        public string units;
        public string note;
        public RoomSpec[] rooms;
        public WallSpec[] walls;
        public StairsSpec stairs;
        public BoundarySpec[] invisible_boundaries;
        public PropSpec[] props;
        public MarkerSpec[] markers;
        public DecorativeArchSpec[] decorative_arches;
    }

    [Serializable]
    public class RoomSpec
    {
        public string id;
        public string label;
        public float x_min;
        public float x_max;
        public float z_min;
        public float z_max;
        public float floor_y;
        public float floor_thickness;
    }

    [Serializable]
    public class WallSpec
    {
        public string id;
        public string axis;
        public float @fixed;
        public float start;
        public float end;
        public float base_y;
        public float top_y;
        public float thickness;
        public OpeningSpec[] openings;
    }

    [Serializable]
    public class OpeningSpec
    {
        public string id;
        public float start;
        public float end;
        public float clear_height;
        public float base_y;
        public string kind;
    }

    [Serializable]
    public class StairsSpec
    {
        public string id;
        public float x_min;
        public float x_max;
        public float z_min;
        public float z_max;
        public float lower_y;
        public float upper_y;
        public int steps;
        public float rise;
        public float tread;
        public string ascending_direction;
        public string descending_direction;
        public LandingSpec landing;
        public RailSpec rail;
        public StorageArchSpec storage_arch;
    }

    [Serializable]
    public class LandingSpec
    {
        public float x_min;
        public float x_max;
        public float z_min;
        public float z_max;
        public float top_y;
        public float thickness;
    }

    [Serializable]
    public class RailSpec
    {
        public float height;
        public string side;
    }

    [Serializable]
    public class StorageArchSpec
    {
        public float center_x;
        public float z;
        public float clear_width;
        public float clear_height;
        public float depth;
        public bool decorative;
    }

    [Serializable]
    public class BoundarySpec
    {
        public string id;
        public string axis;
        public float @fixed;
        public float start;
        public float end;
    }

    [Serializable]
    public class PropSpec
    {
        public string id;
        public float[] center;
        public float[] size;
        public string shape;
    }

    [Serializable]
    public class MarkerSpec
    {
        public string id;
        public float[] position;
        public string facing;
        public string note;
    }

    [Serializable]
    public class DecorativeArchSpec
    {
        public string id;
        public string wall;
        public float center_z;
        public float clear_width;
        public float clear_height;
        public float depth;
    }

    public static class CavaGeometryLoader
    {
        public static CavaGeometrySpec LoadCanonicalSpec(out string sourceInfo)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string externalJson = Path.Combine(projectRoot, "Cava_AntiGravity", "Geometria_Unity.json");

            if (File.Exists(externalJson))
            {
                string raw = File.ReadAllText(externalJson);
                sourceInfo = externalJson;
                return ParseSpec(raw);
            }

            sourceInfo = "Especificación canónica embebida (Geometria_Unity.json v1.0)";
            return ParseSpec(CanonicalJson);
        }

        private static CavaGeometrySpec ParseSpec(string json)
        {
            // JsonUtility handles standard fields; 'fixed' is a C# keyword so we map "fixed" -> "fixed_coord" if needed,
            // or use @fixed which Unity's JsonUtility maps directly to "fixed". Let's normalize cleanly for safety.
            return JsonUtility.FromJson<CavaGeometrySpec>(json);
        }

        private const string CanonicalJson = @"{
  ""version"": ""1.0"",
  ""units"": ""meters; Unity X horizontal, Y up, Z positive toward exterior; all bounds in world coordinates"",
  ""note"": ""New technical reconstruction, not measurements extracted from images. Single entry relocated to original upper stair landing; original front room repurposed as annex."",
  ""rooms"": [
    { ""id"": ""salon"", ""label"": ""Salón principal"", ""x_min"": 0, ""x_max"": 12, ""z_min"": 0, ""z_max"": 8, ""floor_y"": 0, ""floor_thickness"": 0.3 },
    { ""id"": ""vestibulo"", ""label"": ""Anexo / recepción"", ""x_min"": 0, ""x_max"": 5, ""z_min"": -3, ""z_max"": 0, ""floor_y"": 0, ""floor_thickness"": 0.3 },
    { ""id"": ""cata"", ""label"": ""Sala de cata"", ""x_min"": 7, ""x_max"": 11, ""z_min"": -4, ""z_max"": 0, ""floor_y"": 0, ""floor_thickness"": 0.3 },
    { ""id"": ""pasillo"", ""label"": ""Pasillo de vinos"", ""x_min"": 12, ""x_max"": 15.5, ""z_min"": 3, ""z_max"": 13, ""floor_y"": 0, ""floor_thickness"": 0.3 },
    { ""id"": ""oficina"", ""label"": ""Oficina antigua"", ""x_min"": 12, ""x_max"": 17, ""z_min"": -1, ""z_max"": 3, ""floor_y"": 0, ""floor_thickness"": 0.3 },
    { ""id"": ""escalera"", ""label"": ""Caja de escalera"", ""x_min"": 5.5, ""x_max"": 10.5, ""z_min"": 8, ""z_max"": 13.6, ""floor_y"": 0, ""floor_thickness"": 0.3 },
    { ""id"": ""exterior"", ""label"": ""Exterior elevado"", ""x_min"": 5.5, ""x_max"": 10.5, ""z_min"": 13.6, ""z_max"": 17.6, ""floor_y"": 2.4, ""floor_thickness"": 0.3 }
  ],
  ""walls"": [
    { ""id"": ""Salon_O"", ""axis"": ""Z"", ""fixed"": 0, ""start"": 0, ""end"": 8, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Salon_S"", ""axis"": ""X"", ""fixed"": 0, ""start"": 0, ""end"": 12, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [
      { ""id"": ""Acceso_anexo"", ""start"": 1.5, ""end"": 3.5, ""clear_height"": 3, ""base_y"": 0, ""kind"": ""arch"" },
      { ""id"": ""Acceso_cata"", ""start"": 8, ""end"": 10, ""clear_height"": 3, ""base_y"": 0, ""kind"": ""arch"" }
    ]},
    { ""id"": ""Salon_N1"", ""axis"": ""X"", ""fixed"": 8, ""start"": 0, ""end"": 5.5, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Salon_N2"", ""axis"": ""X"", ""fixed"": 8, ""start"": 10.5, ""end"": 12, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Salon_E"", ""axis"": ""Z"", ""fixed"": 12, ""start"": 0, ""end"": 8, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [
      { ""id"": ""Acceso_oficina"", ""start"": 0.6, ""end"": 2.4, ""clear_height"": 2.8, ""base_y"": 0, ""kind"": ""arch"" },
      { ""id"": ""Acceso_pasillo"", ""start"": 5, ""end"": 7.5, ""clear_height"": 3, ""base_y"": 0, ""kind"": ""arch"" }
    ]},
    { ""id"": ""Anexo_O"", ""axis"": ""Z"", ""fixed"": 0, ""start"": -3, ""end"": 0, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Anexo_S"", ""axis"": ""X"", ""fixed"": -3, ""start"": 0, ""end"": 5, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Anexo_E"", ""axis"": ""Z"", ""fixed"": 5, ""start"": -3, ""end"": 0, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Cata_O"", ""axis"": ""Z"", ""fixed"": 7, ""start"": -4, ""end"": 0, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Cata_S"", ""axis"": ""X"", ""fixed"": -4, ""start"": 7, ""end"": 11, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Cata_E"", ""axis"": ""Z"", ""fixed"": 11, ""start"": -4, ""end"": 0, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Oficina_O"", ""axis"": ""Z"", ""fixed"": 12, ""start"": -1, ""end"": 0, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Oficina_S"", ""axis"": ""X"", ""fixed"": -1, ""start"": 12, ""end"": 17, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Oficina_E"", ""axis"": ""Z"", ""fixed"": 17, ""start"": -1, ""end"": 3, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Oficina_N"", ""axis"": ""X"", ""fixed"": 3, ""start"": 12, ""end"": 17, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [
      { ""id"": ""Acceso_oficina_pasillo"", ""start"": 13, ""end"": 14.5, ""clear_height"": 2.6, ""base_y"": 0, ""kind"": ""arch"" }
    ]},
    { ""id"": ""Pasillo_O"", ""axis"": ""Z"", ""fixed"": 12, ""start"": 8, ""end"": 13, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Pasillo_N"", ""axis"": ""X"", ""fixed"": 13, ""start"": 12, ""end"": 15.5, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Pasillo_E"", ""axis"": ""Z"", ""fixed"": 15.5, ""start"": 3, ""end"": 13, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Escalera_O"", ""axis"": ""Z"", ""fixed"": 5.5, ""start"": 8, ""end"": 13.6, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Escalera_E"", ""axis"": ""Z"", ""fixed"": 10.5, ""start"": 8, ""end"": 13.6, ""base_y"": 0, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [] },
    { ""id"": ""Fachada"", ""axis"": ""X"", ""fixed"": 13.6, ""start"": 5.5, ""end"": 10.5, ""base_y"": 2.4, ""top_y"": 5.6, ""thickness"": 0.35, ""openings"": [
      { ""id"": ""Puerta_doble"", ""start"": 7.8, ""end"": 9.8, ""clear_height"": 2.8, ""base_y"": 2.4, ""kind"": ""arch"" }
    ]}
  ],
  ""stairs"": {
    ""id"": ""Escalera_principal"",
    ""x_min"": 7.8, ""x_max"": 9.8, ""z_min"": 8, ""z_max"": 11.6,
    ""lower_y"": 0, ""upper_y"": 2.4, ""steps"": 12, ""rise"": 0.2, ""tread"": 0.3,
    ""ascending_direction"": ""+Z"", ""descending_direction"": ""-Z"",
    ""landing"": { ""x_min"": 5.5, ""x_max"": 10.5, ""z_min"": 11.6, ""z_max"": 13.6, ""top_y"": 2.4, ""thickness"": 0.25 },
    ""rail"": { ""height"": 1, ""side"": ""left (X=7.8), across exposed landing edge except stair opening"" },
    ""storage_arch"": { ""center_x"": 6.65, ""z"": 11.6, ""clear_width"": 1.5, ""clear_height"": 1.95, ""depth"": 0.35, ""decorative"": true }
  },
  ""invisible_boundaries"": [
    { ""id"": ""Limite_O"", ""axis"": ""Z"", ""fixed"": 5.5, ""start"": 13.6, ""end"": 17.6 },
    { ""id"": ""Limite_E"", ""axis"": ""Z"", ""fixed"": 10.5, ""start"": 13.6, ""end"": 17.6 },
    { ""id"": ""Limite_N"", ""axis"": ""X"", ""fixed"": 17.6, ""start"": 5.5, ""end"": 10.5 }
  ],
  ""props"": [
    { ""id"": ""Rack_01"", ""center"": [2.4, 0.65, 4.6], ""size"": [1.1, 1.3, 3.4] },
    { ""id"": ""Rack_02"", ""center"": [4.7, 0.65, 4.6], ""size"": [1.1, 1.3, 3.4] },
    { ""id"": ""Mesa_Trabajo"", ""center"": [9.8, 0.5, 2.3], ""size"": [1.1, 1, 2.2] },
    { ""id"": ""Mesa_Oficina"", ""center"": [15.6, 0.45, 0.3], ""size"": [1.8, 0.9, 0.8] },
    { ""id"": ""Mesa_Cata"", ""center"": [9, 0.45, -2.4], ""size"": [1.2, 0.9, 1.2], ""shape"": ""cylinder"" },
    { ""id"": ""Rack_Pasillo"", ""center"": [14.9, 0.9, 9], ""size"": [0.65, 1.8, 6] },
    { ""id"": ""Barriles_Bajo_Descanso"", ""center"": [6.7, 0.6, 12.5], ""size"": [1.3, 1.2, 1.1] }
  ],
  ""markers"": [
    { ""id"": ""PlayerSpawn"", ""position"": [8.8, 2.4, 16.5], ""facing"": ""-Z"", ""note"": ""foot position; adjust pivot"" },
    { ""id"": ""DoorInteract"", ""position"": [8.8, 2.4, 13.6] },
    { ""id"": ""VictimPlaceholder"", ""position"": [7.5, 0, 3.2] },
    { ""id"": ""RavenOptional"", ""position"": [6.7, 2.4, 15.3] },
    { ""id"": ""CrimeClue_Office"", ""position"": [15.6, 0.9, 0.3] }
  ],
  ""decorative_arches"": [
    { ""id"": ""Niche_Salon_1"", ""wall"": ""Salon_O"", ""center_z"": 1.4, ""clear_width"": 2, ""clear_height"": 3, ""depth"": 0.35 },
    { ""id"": ""Niche_Salon_2"", ""wall"": ""Salon_O"", ""center_z"": 4, ""clear_width"": 2, ""clear_height"": 3, ""depth"": 0.35 },
    { ""id"": ""Niche_Salon_3"", ""wall"": ""Salon_O"", ""center_z"": 6.6, ""clear_width"": 2, ""clear_height"": 3, ""depth"": 0.35 },
    { ""id"": ""Niche_Pasillo_1"", ""wall"": ""Pasillo_E"", ""center_z"": 5, ""clear_width"": 2, ""clear_height"": 3, ""depth"": 0.35 },
    { ""id"": ""Niche_Pasillo_2"", ""wall"": ""Pasillo_E"", ""center_z"": 8, ""clear_width"": 2, ""clear_height"": 3, ""depth"": 0.35 },
    { ""id"": ""Niche_Pasillo_3"", ""wall"": ""Pasillo_E"", ""center_z"": 11, ""clear_width"": 2, ""clear_height"": 3, ""depth"": 0.35 }
  ]
}";
    }
}
