using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	// Where an ally can get to by walking, jumping, dropping and opening doors.
	// A spot is the tile their feet are in, with something to stand on underneath.
	public static class Paths
	{
		public const int RangeX = 32;
		public const int RangeY = 20;
		public const int JumpHeight = 6; // the gap between floors
		private const int JumpWidth = 4;
		private const int BodyHeight = 3;

		private const float JumpCost = 3f; // on top of the distance, so walking wins wherever it can

		// Spots from cheapest to get to, with that cost, and where each was reached from
		public record Map(List<(Point spot, float cost)> Spots, Dictionary<Point, Point> From)
		{
			public List<Point> Route(Point to) {
				var route = new List<Point>();
				for (Point at = to; From.TryGetValue(at, out Point before) && before != at; at = before)
					route.Add(at);

				route.Reverse();
				return route;
			}
		}

		public static Point FeetOf(NPC npc) => new((int)(npc.Center.X / 16f), (int)((npc.Bottom.Y - 2f) / 16f));

		public static bool IsPlatform(int x, int y) {
			Tile tile = Main.tile[x, y];
			return tile.HasUnactuatedTile && Main.tileSolidTop[tile.TileType];
		}

		private static bool IsDoor(Tile tile) => TileLoader.OpenDoorID(tile) >= 0 || tile.TileType == TileID.TallGateClosed;

		// Half blocks and slopes with the flat side down are walked over, not gone around
		public static bool IsRamp(int x, int y) {
			Tile tile = Main.tile[x, y];
			return tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]
				&& tile.BlockType is BlockType.HalfBlock or BlockType.SlopeDownLeft or BlockType.SlopeDownRight;
		}

		private static bool Blocked(int x, int y) {
			Tile tile = Main.tile[x, y];
			if (tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Lava)
				return true;

			return tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && !IsDoor(tile) && !IsRamp(x, y);
		}

		private static bool Floor(int x, int y) {
			Tile tile = Main.tile[x, y];
			if (!tile.HasUnactuatedTile)
				return false;

			if (Main.tileSolidTop[tile.TileType])
				return tile.TileFrameY == 0 || TileID.Sets.Platforms[tile.TileType];

			return Main.tileSolid[tile.TileType] && !IsDoor(tile);
		}

		// Room for the body with its feet in this tile
		private static bool Clear(int x, int y) {
			for (int i = 0; i < BodyHeight; i++) {
				if (Blocked(x, y - i))
					return false;
			}
			return true;
		}

		// Solid ground of any shape, apart from platforms and doors
		public static bool IsGround(int x, int y) => Blocked(x, y) || IsRamp(x, y);

		// A hole or slot one tile wide is too narrow for them: they cannot get into it, and they walk
		// straight across the top of it.
		private static bool Narrow(int x, int y) => IsGround(x - 1, y) && IsGround(x + 1, y);

		private static bool Standable(int x, int y) =>
			Clear(x, y) && !Narrow(x, y) && (Floor(x, y + 1) || Narrow(x, y + 1));

		// The spot an ally is standing on, allowing for hanging over an edge
		public static Point? Start(NPC npc) {
			Point feet = FeetOf(npc);
			foreach (int dy in new[] { 0, 1 }) {
				foreach (int dx in new[] { 0, -1, 1 }) {
					if (WorldGen.InWorld(feet.X + dx, feet.Y + dy, 40) && Standable(feet.X + dx, feet.Y + dy))
						return new Point(feet.X + dx, feet.Y + dy);
				}
			}
			return null;
		}

		public static Map Explore(Point start, int rangeX = RangeX, int rangeY = RangeY) {
			var spots = new List<(Point, float)>();
			var from = new Dictionary<Point, Point> { [start] = start };
			var costs = new Dictionary<Point, float> { [start] = 0f };
			var open = new PriorityQueue<Point, float>();
			open.Enqueue(start, 0f);

			while (open.TryDequeue(out Point at, out float cost)) {
				if (cost > costs[at])
					continue; // a cheaper way here was already followed

				spots.Add((at, cost));
				foreach ((Point next, float step) in Moves(at)) {
					if (Math.Abs(next.X - start.X) > rangeX || Math.Abs(next.Y - start.Y) > rangeY || !WorldGen.InWorld(next.X, next.Y, 40))
						continue;

					float total = cost + step;
					if (costs.TryGetValue(next, out float known) && known <= total)
						continue;

					costs[next] = total;
					from[next] = at;
					open.Enqueue(next, total);
				}
			}

			return new Map(spots, from);
		}

		private static IEnumerable<(Point, float)> Moves(Point at) {
			foreach (int side in new[] { -1, 1 }) {
				int x = at.X + side;
				if (Standable(x, at.Y))
					yield return (new Point(x, at.Y), 1f);
				else if (Clear(x, at.Y) && Fall(x, at.Y) is Point below)
					yield return (below, 1f + (below.Y - at.Y) * 0.2f);

				// A single block up is just stepped onto
				if (Standable(x, at.Y - 1) && Clear(at.X, at.Y - 1))
					yield return (new Point(x, at.Y - 1), 1.3f);
			}

			// Jumps: straight up as far as there is headroom, then across onto a ledge or over a gap
			for (int up = 0; up <= JumpHeight; up++) {
				int y = at.Y - up;
				if (!Clear(at.X, y))
					break;

				if (up > 0 && Standable(at.X, y))
					yield return (new Point(at.X, y), up + JumpCost); // up through a platform

				foreach (int side in new[] { -1, 1 }) {
					bool gap = false;
					for (int across = 1; across <= JumpWidth && Clear(at.X + side * across, y); across++) {
						int x = at.X + side * across;
						// On the level, only jump if there is something to jump over
						if ((up > 0 || (across > 1 && gap)) && Standable(x, y))
							yield return (new Point(x, y), across + up + JumpCost);
						gap |= !Floor(x, at.Y + 1);
					}
				}
			}

			// Down through a platform
			if (IsPlatform(at.X, at.Y + 1) && Fall(at.X, at.Y + 1) is Point under)
				yield return (under, 1f + (under.Y - at.Y) * 0.2f);
		}

		private static Point? Fall(int x, int y) {
			for (int down = 1; down <= RangeY; down++) {
				if (!WorldGen.InWorld(x, y + down, 40) || !Clear(x, y + down))
					return null;
				if (Standable(x, y + down))
					return new Point(x, y + down);
			}
			return null;
		}
	}
}
