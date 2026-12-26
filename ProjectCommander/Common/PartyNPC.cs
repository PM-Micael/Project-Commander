using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ProjectCommander.Content.Buffs;
using ProjectCommander.Content.Weapons;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	// What a town NPC does while in the party of a commander: stay with them and fight. For anyone
	// without the set's buff they carry on as in vanilla.
	public partial class PartyNPC : GlobalNPC
	{
		private const float StartFollowing = 6 * 16f;
		private const float Lost = 60 * 16f;
		private const float DefendRange = 10 * 16f;
		private const float Leash = 30 * 16f; // further than this from the player, catching up comes first
		private const int LostLimit = 180;
		private const int ReplanEvery = 30;
		private const int MarchReplan = 6; // while the commander is on the move with the banner up
		private const float MarchSpeed = 1f; // faster than this counts as on the move
		private const float LeadTicks = 15f; // how far ahead of a moving commander they look
		private const float Edge = 8f; // this close to the edge of an aura counts as leaving it
		private const float BackInside = 0.75f; // of the radius: having left, how far in they come

		private bool marching;
		private float lastLeash; // to notice the aura being resized
		private bool rushing;

		private bool following; // our movement is in charge, not the normal AI
		private bool moving;
		private int replanTicks; // until the route to the player is planned again
		private int lostTicks;
		private int knockbackTicks;

		public override bool InstancePerEntity => true;

		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => lateInstantiation && Roster.CanJoin(entity);

		private static bool InParty(NPC npc) => Main.netMode == NetmodeID.SinglePlayer && Roster.Serving(npc.type);

		// No talking to party members, so a stray click mid-fight does nothing
		public override bool? CanChat(NPC npc) => InParty(npc) ? false : null;

		public override bool? CanFallThroughPlatforms(NPC npc) => following ? dropping : null;

		public override bool PreAI(NPC npc) {
			if (SwingTicks > 0)
				SwingTicks--;
			if (ShotTicks > 0)
				ShotTicks--;
			if (fireCooldown > 0)
				fireCooldown--;

			Player player = Main.LocalPlayer;
			if (InParty(npc) && player.HasBuff<BattleCry>() && Main.rand.NextBool(4))
				Dust.NewDust(npc.position, npc.width, npc.height, DustID.GoldFlame, 0f, -1f);

			if (!InParty(npc) || player.dead || !player.HasBuff<InCommand>()) {
				Release(npc);
				return true;
			}

			CloseDoorBehind(npc);

			// An aura, around the planted banner or a commander carrying one, is a boundary: anywhere inside it
			// will do. Without a banner they follow the commander.
			bool aura = Orders.Banner != null || Orders.Carried;
			Vector2 anchor = Orders.Banner ?? player.Bottom;
			Vector2 center = Orders.Banner is Vector2 planted ? planted - new Vector2(0f, 24f) : player.Center; // as drawn
			float leash = aura ? Orders.AuraRadius : Leash;
			float distance = aura ? Vector2.Distance(npc.Center, center) : Vector2.Distance(npc.Bottom, anchor);

			bool stranded = moving && following && npc.velocity.Y == 0f && (route == null || route.Count == 0);
			lostTicks = distance > Lost || (stranded && distance > StartFollowing) ? lostTicks + 1 : 0;
			if (lostTicks > LostLimit)
				CatchUp(npc, anchor);

			// Those with nothing to attack with defend themselves their own way
			if (ArchetypeOf(npc) == Archetype.None && npc.type != NPCID.Dryad && distance < leash && Threatened(npc)) {
				Release(npc);
				return true;
			}

			following = true;
			npc.ai[0] = 0f;
			Mend(npc);
			Ward(npc);

			// Let a hit push them back before they carry on
			if (npc.justHit && npc.knockBackResist > 0f)
				knockbackTicks = 12;
			if (knockbackTicks > 0) {
				knockbackTicks--;
				npc.velocity.X *= 0.9f;
				ShootOnTheMove(npc);
				return false;
			}

			// A new size takes effect at once
			if (leash != lastLeash) {
				lastLeash = leash;
				hasShot = false;
				thinkTicks = replanTicks = 0;
			}

			// A rush is no use to someone still following an old plan
			Rush rush = player.GetModPlayer<Rush>();
			if (rush.Active && !rushing)
				thinkTicks = replanTicks = 0;
			rushing = rush.Active;
			if (rushing && Main.rand.NextBool(3))
				Dust.NewDust(npc.position, npc.width, npc.height, DustID.GoldFlame, -npc.velocity.X * 0.3f, 0f);

			// Look a little ahead of a commander on the move, so the party goes before the aura has left them
			bool wasMarching = marching;
			marching = Orders.Carried && Math.Abs(player.velocity.X) > MarchSpeed;
			if (marching != wasMarching)
				replanTicks = 0;

			Vector2 ahead = center;
			if (marching)
				ahead.X += MathHelper.Clamp(player.velocity.X * LeadTicks, -leash / 2f, leash / 2f);

			if (aura) {
				float offCentre = Vector2.Distance(npc.Center, ahead);
				if (offCentre > leash - Edge)
					moving = true;
				else if (offCentre < leash * BackInside)
					moving = false;
			}

			// Getting back inside comes before choosing where to fight from
			if ((aura ? !moving : distance < leash) && Fight(npc, center, leash)) {
				if (!aura)
					moving = false;
				replanTicks = 0;
				Face(npc);
				return false;
			}

			// They keep shooting while they run
			if (aura)
				Stay(npc, spot => Vector2.Distance(Middle(spot), ahead), leash * BackInside - Edge);
			else
				TrailAfter(npc, anchor);
			ShootOnTheMove(npc);
			Face(npc);
			return false;
		}

		// Where their middle would be, standing on a spot
		private static Vector2 Middle(Point spot) => new(spot.X * 16 + 8, spot.Y * 16 - 8);

		private void TrailAfter(NPC npc, Vector2 anchor) {
			// Each stands a little further out than the one before, on whichever side they already are
			int place = Math.Max(0, Roster.Party.IndexOf(npc.type));
			float side = npc.Center.X < anchor.X ? -1f : 1f;
			var wanted = new Vector2(anchor.X + side * (2 + place) * 16f, anchor.Y);

			if (Vector2.Distance(npc.Bottom, wanted) > StartFollowing)
				moving = true;
			else if (Math.Abs(npc.Center.X - wanted.X) < 16f && Math.Abs(npc.Bottom.Y - wanted.Y) < 24f)
				moving = false;

			// The reachable spot nearest to there, which also works while the player is in the air
			Vector2 target = wanted - new Vector2(0f, 24f);
			Stay(npc, spot => Vector2.Distance(Middle(spot), target), 0f);
		}

		// Stands still, or while moving heads for the first spot close enough, failing which the closest
		private void Stay(NPC npc, Func<Point, float> distanceFrom, float closeEnough) {
			hasShot = false; // the route is ours again, so any plan for a fight is gone

			replanTicks--;
			if (npc.velocity.Y == 0f && (!moving || replanTicks <= 0) && Paths.Start(npc) is Point start) {
				replanTicks = marching ? MarchReplan : ReplanEvery;
				route = null;
				step = 0;

				if (moving) {
					Paths.Map map = Paths.Explore(start, 70, 40);
					Point best = start;
					float bestDistance = distanceFrom(start);
					// Spots come cheapest to get to first
					foreach ((Point spot, _) in map.Spots) {
						if (bestDistance < closeEnough)
							break;

						float away = distanceFrom(spot);
						if (away < bestDistance) {
							best = spot;
							bestDistance = away;
						}
					}

					route = map.Route(best);
					// Hanging over an edge, the route starts from the spot beside them: go to it first
					if (start.X != Paths.FeetOf(npc).X)
						route.Insert(0, start);
				}
			}

			if (route == null || route.Count == 0) {
				if (npc.velocity.Y == 0f) {
					npc.velocity.X = 0f;
					npc.direction = Main.LocalPlayer.Center.X < npc.Center.X ? -1 : 1;
				}
			}
			else if (Follow(npc, RunSpeed)) {
				replanTicks = marching ? 0 : Math.Min(replanTicks, 6);
			}
		}

		// Look where the last shot went, even while moving the other way
		private void Face(NPC npc) =>
			npc.spriteDirection = ShotTicks > 0 && ShotAim.X != 0f ? Math.Sign(ShotAim.X) : npc.direction;

		private void Stay(NPC npc, Vector2 anchor, float leash) {
			hasShot = false; // the route is ours again, so any plan for a fight is gone
			// Each stands a little further out than the one before, on whichever side they already are,
			// but never far out in a small aura
			int place = Math.Max(0, Roster.Party.IndexOf(npc.type));
			float side = npc.Center.X < anchor.X ? -1f : 1f;
			var wanted = new Vector2(anchor.X + side * Math.Min((2 + place) * 16f, leash * 0.5f), anchor.Y);

			float away = Vector2.Distance(npc.Bottom, wanted);
			if (marching) {
				// Head for where the commander is going, without waiting to be left behind
				Player player = Main.LocalPlayer;
				wanted.X = anchor.X + player.velocity.X * LeadTicks - Math.Sign(player.velocity.X) * place * 16f;
				away = Vector2.Distance(npc.Bottom, wanted);
				moving = away > 12f;
			}
			// How far they let themselves drift follows the size of the aura
			else if (away > (leash < Leash ? leash * 0.4f : StartFollowing))
				moving = true;
			else if (Math.Abs(npc.Center.X - wanted.X) < 16f && Math.Abs(npc.Bottom.Y - wanted.Y) < 24f)
				moving = false;

			replanTicks--;
			if (npc.velocity.Y == 0f && (!moving || replanTicks <= 0) && Paths.Start(npc) is Point start) {
				replanTicks = marching ? MarchReplan : ReplanEvery;
				route = null;
				step = 0;

				if (moving) {
					// The reachable spot nearest to there, which also works while the player is in the air
					// A smaller search when close, as this runs often on the march
					bool near = away < 25 * 16f;
					Paths.Map map = Paths.Explore(start, near ? 32 : 70, near ? 20 : 40);
					var target = new Vector2(wanted.X / 16f - 0.5f, (wanted.Y - 2f) / 16f - 0.5f);
					Point best = start;
					foreach ((Point spot, _) in map.Spots) {
						if (Vector2.DistanceSquared(spot.ToVector2(), target) < Vector2.DistanceSquared(best.ToVector2(), target))
							best = spot;
					}

					route = map.Route(best);
					// Hanging over an edge, the route starts from the spot beside them: go to it first
					if (start.X != Paths.FeetOf(npc).X)
						route.Insert(0, start);
				}
			}

			if (route == null || route.Count == 0) {
				if (npc.velocity.Y == 0f) {
					npc.velocity.X = 0f;
					npc.direction = Main.LocalPlayer.Center.X < npc.Center.X ? -1 : 1;
				}
			}
			else if (Follow(npc, RunSpeed)) {
				replanTicks = marching ? 0 : Math.Min(replanTicks, 6);
			}
		}

		public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) {
			if (SwingTicks > 0)
				Swing.Draw(spriteBatch, npc, SwingItem, SwingTicks, screenPos, drawColor);
			else if (ShotTicks > 0)
				DrawShot(spriteBatch, npc, screenPos, drawColor);
		}

		// What a party member gets from the commander's uniform, the horn, and standing in a banner's aura
		private static (float damage, int defense) Bonuses(NPC npc) {
			if (!InParty(npc))
				return (0f, 0);

			CommanderPlayer commander = Main.LocalPlayer.GetModPlayer<CommanderPlayer>();
			float damage = commander.AllyDamage;
			int defense = commander.AllyDefense;

			if (Main.LocalPlayer.HasBuff<BattleCry>()) {
				damage += BattleCry.Damage - 1f;
				defense += BattleCry.Defense;
			}

			if (Orders.Flying is CommandBanner banner && Vector2.Distance(npc.Center, Orders.AuraCentre) <= Orders.AuraRadius) {
				damage += banner.AuraDamage;
				defense += banner.AuraDefense;
			}

			return (damage, defense);
		}

		private static int Strength(NPC npc, int damage) => (int)Math.Round(damage * (1f + Bonuses(npc).damage));

		public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers) =>
			modifiers.Defense.Flat += Bonuses(npc).defense;

		// For those fighting their own way, without the set or a stock weapon
		public override void TownNPCAttackStrength(NPC npc, ref int damage, ref float knockback) => damage = Strength(npc, damage);

		private static bool Threatened(NPC npc) {
			foreach (NPC other in Main.ActiveNPCs) {
				if (!other.friendly && other.damage > 0 && other.lifeMax > 5 && Vector2.Distance(other.Center, npc.Center) < DefendRange
					&& Collision.CanHit(npc.position, npc.width, npc.height, other.position, other.width, other.height))
					return true;
			}
			return false;
		}

		public void CatchUp(NPC npc, Vector2 to) {
			npc.Bottom = to;
			npc.velocity = Vector2.Zero;
			route = null;
			hasShot = false;
			lostTicks = 0;
			for (int i = 0; i < 12; i++)
				Dust.NewDust(npc.position, npc.width, npc.height, DustID.Smoke);
		}

		// Hand control back to the normal AI from a clean state
		private void Release(NPC npc) {
			if (!following)
				return;

			following = moving = dropping = hasShot = false;
			route = null;
			npc.ai[0] = npc.ai[1] = npc.ai[2] = 0f;
			npc.netUpdate = true;
		}
	}
}
