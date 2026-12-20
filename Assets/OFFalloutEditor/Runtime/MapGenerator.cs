using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum GeneratedMapStyle
    {
        Town,
        Wasteland,
        Cave
    }

    public sealed class MapGeneratorParameters
    {
        public FalloutGame Game = FalloutGame.Fallout2;
        public string Name = "GENMAP.MAP";
        public int Seed = 1;
        public GeneratedMapStyle Style = GeneratedMapStyle.Town;
        public int AreaPercent = 80;
        public int ElevationCount = 1;
        public int GroundTile = 12;
        public int DetailTile = 13;
        public int RoofTile = 2048;
        public int Buildings = 6;
        public int SceneryCount = 24;
        public int CritterCount = 6;
        public int ItemCount = 8;
    }

    /// <summary>Builds a playable map from a seed and a few parameters. Same seed gives the same map.</summary>
    public static class MapGenerator
    {
        public static string Generate(FalloutMap map, MapGeneratorParameters p, ProtoDatabase protos)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (p == null) throw new ArgumentNullException(nameof(p));

            int elevCount = Math.Max(1, Math.Min(MapConstants.ElevationCount, p.ElevationCount));
            int margin = Math.Max(0, Math.Min(40, (100 - Math.Max(20, Math.Min(96, p.AreaPercent))) / 2));
            int x0 = margin, x1 = 99 - margin, y0 = margin, y1 = 99 - margin;
            int ground = p.GroundTile & 0x0FFF;
            int detail = p.DetailTile & 0x0FFF;
            int roof = p.RoofTile & 0x0FFF;

            var rng = new Random(p.Seed);
            map.Version = (int)p.Game;
            map.Name = MapNaming.Normalize(p.Name);
            map.ScriptIndex = 0;
            map.Darkness = 1;
            map.EnteringElevation = 0;
            map.EnteringRotation = 0;
            for (int e = 0; e < elevCount; e++) map.EnsureElevation(e);
            for (int e = elevCount; e < MapConstants.ElevationCount; e++) map.RemoveElevation(e);
            map.Tiles[0] = FalloutMap.CreateEmptyTileBlock();

            int cx = (x0 + x1) / 2;
            int cy = (y0 + y1) / 2;
            map.EnteringTile = (2 * cy) * MapConstants.HexWidth + 2 * cx;

            int buildings = 0;
            if (p.Style == GeneratedMapStyle.Town) buildings = BuildTown(map, rng, x0, y0, x1, y1, ground, detail, roof, Math.Max(0, Math.Min(30, p.Buildings)));
            else if (p.Style == GeneratedMapStyle.Wasteland) BuildWasteland(map, rng, x0, y0, x1, y1, ground, detail);
            else BuildCave(map, rng, x0, y0, x1, y1, cx, cy, ground, detail);

            int objects = 0;
            if (protos != null)
            {
                objects += Scatter(map, protos, rng, x0, y0, x1, y1, ObjectType.Critter, Math.Max(0, Math.Min(80, p.CritterCount)));
                objects += Scatter(map, protos, rng, x0, y0, x1, y1, ObjectType.Scenery, Math.Max(0, Math.Min(200, p.SceneryCount)));
                objects += Scatter(map, protos, rng, x0, y0, x1, y1, ObjectType.Item, Math.Max(0, Math.Min(120, p.ItemCount)));
            }

            return "Generated " + p.Style + " map " + map.Name + " (seed " + p.Seed + ", " + elevCount + " elevation(s), " + buildings + " building(s), " + objects + " object(s)).";
        }

        private static int BuildTown(FalloutMap map, Random rng, int x0, int y0, int x1, int y1, int ground, int detail, int roof, int buildingCount)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    SetFloor(map, x, y, ground);

            int cx = (x0 + x1) / 2;
            int cy = (y0 + y1) / 2;
            for (int x = x0; x <= x1; x++)
            {
                SetFloor(map, x, cy, detail);
                SetFloor(map, x, Math.Min(y1, cy + 1), detail);
            }
            for (int y = y0; y <= y1; y++)
            {
                SetFloor(map, cx, y, detail);
                SetFloor(map, Math.Min(x1, cx + 1), y, detail);
            }

            int built = 0;
            for (int i = 0; i < buildingCount; i++)
            {
                int w = Rand(rng, 4, 9);
                int h = Rand(rng, 4, 9);
                int bx = Rand(rng, x0, Math.Max(x0, x1 - w));
                int by = Rand(rng, y0, Math.Max(y0, y1 - h));
                for (int y = by; y < by + h && y <= y1; y++)
                    for (int x = bx; x < bx + w && x <= x1; x++)
                        SetRoof(map, x, y, roof);
                built++;
            }
            return built;
        }

        private static void BuildWasteland(FalloutMap map, Random rng, int x0, int y0, int x1, int y1, int ground, int detail)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    SetFloor(map, x, y, ground);

            int patches = Rand(rng, 12, 24);
            for (int i = 0; i < patches; i++)
            {
                float px = x0 + (float)rng.NextDouble() * (x1 - x0);
                float py = y0 + (float)rng.NextDouble() * (y1 - y0);
                float radius = 1.5f + (float)rng.NextDouble() * 4f;
                bool hole = rng.Next(3) == 0;
                int tile = hole ? MapConstants.NoTile : detail;
                for (int y = Math.Max(y0, (int)(py - radius)); y <= Math.Min(y1, (int)(py + radius)); y++)
                {
                    for (int x = Math.Max(x0, (int)(px - radius)); x <= Math.Min(x1, (int)(px + radius)); x++)
                    {
                        float dx = x - px, dy = y - py;
                        if (dx * dx + dy * dy <= radius * radius) SetFloor(map, x, y, tile);
                    }
                }
            }
        }

        private static void BuildCave(FalloutMap map, Random rng, int x0, int y0, int x1, int y1, int cx, int cy, int ground, int detail)
        {
            const int noiseSize = 12;
            var noise = new float[noiseSize, noiseSize];
            for (int ny = 0; ny < noiseSize; ny++)
                for (int nx = 0; nx < noiseSize; nx++)
                    noise[nx, ny] = (float)rng.NextDouble();

            float centerX = cx + ((float)rng.NextDouble() - 0.5f) * 10f;
            float centerY = cy + ((float)rng.NextDouble() - 0.5f) * 10f;
            float radius = Math.Max(8f, (x1 - x0) * 0.40f);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - centerX, dy = y - centerY;
                    float distance = (float)Math.Sqrt(dx * dx + dy * dy) / radius;
                    float value = 1f - distance + (Noise(noise, noiseSize, x * 0.12f, y * 0.12f) - 0.5f) * 0.9f;
                    if (value > 0.12f) SetFloor(map, x, y, ground);
                    else if (value > 0.03f) SetFloor(map, x, y, detail);
                }
            }
            // Always keep the entrance area open.
            for (int y = cy - 2; y <= cy + 2; y++)
                for (int x = cx - 2; x <= cx + 2; x++)
                    if (x >= x0 && x <= x1 && y >= y0 && y <= y1) SetFloor(map, x, y, ground);
        }

        private static float Noise(float[,] noise, int size, float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            float a = noise[((ix % size) + size) % size, ((iy % size) + size) % size];
            float b = noise[(((ix + 1) % size) + size) % size, ((iy % size) + size) % size];
            float c = noise[((ix % size) + size) % size, (((iy + 1) % size) + size) % size];
            float d = noise[(((ix + 1) % size) + size) % size, (((iy + 1) % size) + size) % size];
            float top = a + (b - a) * fx;
            float bottom = c + (d - c) * fx;
            return top + (bottom - top) * fy;
        }

        private static int Scatter(FalloutMap map, ProtoDatabase protos, Random rng, int x0, int y0, int x1, int y1, ObjectType type, int count)
        {
            if (count <= 0) return 0;
            List<ProtoInfo> candidates = protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)type).ToList();
            if (candidates.Count == 0) return 0;
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                ProtoInfo proto = candidates[rng.Next(candidates.Count)];
                int x = Rand(rng, x0, x1);
                int y = Rand(rng, y0, y1);
                int tile = (2 * y) * MapConstants.HexWidth + 2 * x;
                MapObject obj = MapObjectFactory.CreateFromProto(map, proto, tile, 0, rng.Next(6), false);
                map.Objects[0].Add(obj);
                placed++;
            }
            return placed;
        }

        private static void SetFloor(FalloutMap map, int x, int y, int tileId)
        {
            map.SetTileArtId(0, y * MapConstants.SquareWidth + x, false, tileId, 0, false);
        }

        private static void SetRoof(FalloutMap map, int x, int y, int tileId)
        {
            map.SetTileArtId(0, y * MapConstants.SquareWidth + x, true, tileId, 0, false);
        }

        private static int Rand(Random rng, int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return rng.Next(minInclusive, maxInclusive + 1);
        }
    }
}
