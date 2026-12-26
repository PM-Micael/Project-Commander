using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	// Walking and jumping along a route to where the player is
	public partial class PartyNPC
	{
		private const int WaypointLimit = 150;
		private const int SnapAfter = 90; // ticks, 60 to a second

		private List<Point> route;
		private int step;
		private bool dropping; // through a platform
		private int stalledTicks;
		private Vector2 lastPosition;
		private float? climbFloor; // height of the ledge being jumped up to
		private Point waypoint;
		private int waypointTicks;
		private Point? openedDoor;

		// As fast as the commander can run, with whatever boots, buffs or slows they have. Boots only reach
		// their top speed after a run-up, so it counts while the commander is actually moving that fast.
		private static float RunSpeed {
			get {
				Player commander = Main.LocalPlayer;
				float normal = Math.Clamp(Math.Abs(commander.velocity.X), commander.maxRunSpeed, Math.Max(commander.maxRunSpeed, commander.accRunSpeed));
				return Math.Max(normal, commander.GetModPlayer<Rush>().Speed);
			}
		}

		// Where to put their middle when heading for a spot. They are a little wider than a tile, so stay
		// clear of higher ground next to it, or they rest on its lip instead of getting down.
		private static float AimAt(Point spot) {
			bool left = Paths.IsGround(spot.X - 1, spot.Y), right = Paths.IsGround(spot.X + 1, spot.Y);
			return spot.X * 16 + 8 + (left == right ? 0 : left ? 2 : -2);
		}

		// Moves along the route. Returns true once at the end of it.
		private bool Follow(NPC npc, float pace) {
			bool grounded = npc.velocity.Y == 0f;
			Point feet = Paths.FeetOf(npc);

			if (grounded) {
				for (int i = route.Count - 1; i >= step; i--) {
					if (Reached(npc, route[i])) {
						step = i + 1;
						break;
					}
				}
			}

			float speed = pace;
			if (step >= route.Count) {
				// In position
				npc.velocity.X = 0f;
				dropping = false;
				stalledTicks = 0;
				return true;
			}

			Point next = route[step];
			float dx = AimAt(next) - npc.Center.X;
			npc.velocity.X = MathHelper.Clamp(dx, -speed, speed);
			if (Math.Abs(dx) > 1f)
				npc.direction = Math.Sign(dx);

			// Routes go up and then across, so stay put sideways until above the ledge
			if (grounded)
				climbFloor = null;
			else if (climbFloor is float floor && npc.velocity.Y < 0f && npc.Bottom.Y > floor)
				npc.velocity.X = 0f;

			int rise = feet.Y - next.Y;
			dropping = rise < 0 && Math.Abs(next.X - feet.X) <= 1 && Paths.IsPlatform(feet.X, feet.Y + 1);

			if (grounded) {
				// A single step is walked up, unless it turns out to block the way
				int across = Math.Abs(next.X - feet.X);
				if (rise > 1 || (rise == 1 && (across > 1 || npc.collideX)))
					Jump(npc, feet, next, speed);
				else if (rise == 0 && HasGap(feet, next))
					npc.velocity.Y = -5f;
				else if (npc.collideX)
					npc.velocity.Y = -4.5f; // real ledges are jumped above: this only needs to clear a snag
			}

			OpenDoorAhead(npc, new Vector2(next.X * 16 + 8, next.Y * 16 + 16));
			Step(npc, !dropping);

			// Getting nowhere, whatever the reason: hop almost at once, and higher if that fails. Measured from
			// where they last made headway, so shuffling back and forth counts as standing still.
			// Bobbing up and down isn't headway, unless the next spot is straight above or below
			bool headway = Math.Abs(npc.position.X - lastPosition.X) > 3f
				|| (Math.Abs(dx) <= 3f && Math.Abs(npc.position.Y - lastPosition.Y) > 3f);
			if (headway) {
				lastPosition = npc.position;
				stalledTicks = 0;
			}
			else {
				stalledTicks++;
			}

			// Also give up on a step that keeps failing, such as the same jump over and over
			waypointTicks = next == waypoint ? waypointTicks + 1 : 0;
			waypoint = next;
			if (stalledTicks > SnapAfter || waypointTicks > WaypointLimit) {
				waypointTicks = 0;
				npc.Bottom = new Vector2(next.X * 16 + 8, next.Y * 16 + 16);
				npc.velocity = Vector2.Zero;
				stalledTicks = 0;
			}

			return false;
		}

		private void Jump(NPC npc, Point feet, Point next, float speed) {
			int side = Math.Sign(next.X - feet.X);
			// A ledge hanging over the way has to be gone around: up first, then across. Anything resting
			// on the ground is simply jumped onto at a run.
			bool overhang = side == 0;
			if (side != 0 && !IsSolid(feet.X + side, feet.Y)) {
				for (int row = next.Y + 1; row < feet.Y; row++)
					overhang |= IsSolid(feet.X + side, row);
			}

			if (overhang) {
				// An ally is a little wider than a tile: stand clear of the ledge, or their head catches it
				float off = feet.X * 16 + 8 - side * 2 - npc.Center.X;
				if (Math.Abs(off) > 1.5f) {
					npc.velocity.X = MathHelper.Clamp(off, -speed, speed);
					return;
				}

				npc.velocity.X = 0f;
				climbFloor = (next.Y + 1) * 16;
			}

			// Just high enough for the ledge, with more time in the air the farther across it is
			float height = (feet.Y - next.Y) * 16 + 14 + Math.Max(0, Math.Abs(next.X - feet.X) - 1) * 8;
			npc.velocity.Y = -MathF.Sqrt(2f * 0.3f * height) - 0.15f;
		}

		// Over the spot's column and close to its floor. Half blocks and slopes leave them higher or lower
		// than the tile grid says: up to a whole tile on a slope.
		private static bool Reached(NPC npc, Point spot) {
			if ((int)(npc.Center.X / 16f) != spot.X)
				return false;

			float slack = Paths.IsRamp(spot.X, spot.Y) || Paths.IsRamp(spot.X, spot.Y + 1) ? 17f : 9f;
			return Math.Abs(npc.Bottom.Y - (spot.Y + 1) * 16) <= slack;
		}

		// Whether the ground is missing anywhere between two spots on the same level
		private static bool HasGap(Point from, Point to) {
			int side = Math.Sign(to.X - from.X);
			for (int x = from.X + side; side != 0 && x != to.X; x += side) {
				Tile tile = Main.tile[x, from.Y + 1];
				if (!tile.HasUnactuatedTile || !(Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
					return true;
			}
			return false;
		}

		private static bool IsSolid(int x, int y) {
			Tile tile = Main.tile[x, y];
			return tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];
		}

		// Walking over uneven ground the way a townsperson does: down slopes without leaving the ground,
		// and up single blocks, half blocks, furniture and (unless dropping through them) platforms.
		private static void Step(NPC npc, bool ontoPlatforms) {
			if (npc.velocity.Y == 0f && ontoPlatforms)
				Collision.StepDown(ref npc.position, ref npc.velocity, npc.width, npc.height, ref npc.stepSpeed, ref npc.gfxOffY);
			if (npc.velocity.Y >= 0f)
				Collision.StepUp(ref npc.position, ref npc.velocity, npc.width, npc.height, ref npc.stepSpeed, ref npc.gfxOffY, 1, ontoPlatforms, 1);
		}

		private void OpenDoorAhead(NPC npc, Vector2 target) {
			int x = (int)((npc.Center.X + npc.direction * (npc.width / 2 + 8)) / 16f);

			// Check the whole height of the body, not just the feet
			for (int y = (int)((npc.Bottom.Y - 8f) / 16f); y >= (int)(npc.position.Y / 16f); y--) {
				Tile tile = Main.tile[x, y];
				if (!tile.HasTile)
					continue;

				bool door = TileLoader.OpenDoorID(tile) >= 0;
				bool gate = tile.TileType == TileID.TallGateClosed;
				if (!door && !gate)
					continue;

				// A door may be blocked on one side, so try swinging it either way
				bool opened = door
					? WorldGen.OpenDoor(x, y, npc.direction) || WorldGen.OpenDoor(x, y, -npc.direction)
					: WorldGen.ShiftTallGate(x, y, false);

				if (opened) {
					CloseDoor(openedDoor);
					openedDoor = new Point(x, y);
				}
				else {
					// It won't open: slip past it, or go straight to the destination if there's no room
					var beyond = new Vector2((x + npc.direction) * 16 + 8 - npc.width / 2, npc.position.Y);
					if (Collision.SolidCollision(beyond, npc.width, npc.height))
						npc.Bottom = target;
					else
						npc.position = beyond;
				}
				return;
			}
		}

		private void CloseDoorBehind(NPC npc) {
			if (openedDoor is not Point door || Math.Abs(npc.Center.X - (door.X * 16 + 8)) < 48f)
				return;

			CloseDoor(openedDoor);
			openedDoor = null;
		}

		private static void CloseDoor(Point? position) {
			if (position is not Point door)
				return;

			if (Main.tile[door.X, door.Y].TileType == TileID.TallGateOpen)
				WorldGen.ShiftTallGate(door.X, door.Y, true);
			else
				WorldGen.CloseDoor(door.X, door.Y);
		}
	}
}
