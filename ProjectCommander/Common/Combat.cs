using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ProjectCommander.Content.Projectiles;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	public enum Archetype { None, Bow, Gun, Blowpipe, Launcher, Thrown, Magic, Melee }

	// Fighting. An ally finds somewhere they can get to with a clear shot and some distance from the
	// enemy, runs there, and attacks the whole way, as fast as the weapon allows.
	public partial class PartyNPC
	{
		private const float RetreatDistance = 16 * 16f; // when badly hurt
		private const int ThinkInterval = 12;
		private const int TargetsConsidered = 6;
		private const int PoseTicks = 20;
		private const float MarkedRange = 60 * 16f;

		private int thinkTicks;
		private bool hasShot; // whether the current route is a fighting one
		private int fireCooldown;

		// What is being swung, and the ranged weapon being held up, with how much longer for each
		private Item SwingItem;
		private int SwingTicks;
		private Item ShotItem;
		private Vector2 ShotAim;
		private int ShotTicks;

		private static Archetype ArchetypeOf(NPC npc) => npc.type switch {
			NPCID.Guide => Archetype.Bow,
			NPCID.ArmsDealer or NPCID.Painter or NPCID.Pirate or NPCID.Steampunker => Archetype.Gun,
			NPCID.WitchDoctor => Archetype.Blowpipe,
			NPCID.Cyborg => Archetype.Launcher,
			NPCID.Dryad => Archetype.None, // keeps the protective ward
			NPCID.BestiaryGirl => Archetype.Melee, // only swipes at what is close
			_ => NPCID.Sets.AttackType[npc.type] switch {
				0 => Archetype.Thrown,
				2 => Archetype.Magic,
				3 => Archetype.Melee,
				_ => Archetype.None
			}
		};

		// What the thrower's own vanilla attack is: projectile, damage, speed, how often, knockback and how
		// high to aim. The Demolitionist and any not listed use a stock item instead.
		private readonly record struct Throw(int Projectile, int Damage, float Speed, int Interval, float Knockback, float Lob);

		private static Throw? OwnThrow(int type) => type switch {
			NPCID.Merchant => new(48, 12, 9f, 45, 1.5f, 16f),
			NPCID.Nurse => new(583, 8, 8f, 20, 2f, 10f),
			NPCID.GoblinTinkerer => new(24, 15, 5f, 45, 1f, 16f),
			NPCID.Mechanic => new(582, 11, 10f, 30, 3.5f, 0f),
			NPCID.SantaClaus => new(589, 22, 7f, 15, 2f, 10f),
			NPCID.PartyGirl => new(588, 30, 6f, 60, 6f, 16f),
			NPCID.Angler => new(520, 10, 12f, 15, 3f, 16f),
			NPCID.DD2Bartender => new(669, 24, 6f, 60, 9f, 16f),
			NPCID.Golfer => new(721, 15, 8f, 25, 9f, 16f),
			_ => null
		};

		// What each fights with, until they can be given weapons. These never run out.
		private static (int weapon, int ammo) Stock(NPC npc) => npc.type switch {
			NPCID.Demolitionist => (ItemID.Grenade, 0),
			_ => ArchetypeOf(npc) switch {
				Archetype.Bow => (ItemID.WoodenBow, ItemID.WoodenArrow),
				Archetype.Gun => (ItemID.FlintlockPistol, ItemID.MusketBall),
				Archetype.Blowpipe => (ItemID.Blowpipe, ItemID.Seed),
				Archetype.Launcher => (ItemID.GrenadeLauncher, ItemID.RocketI),
				Archetype.Thrown => (ItemID.ThrowingKnife, 0),
				Archetype.Magic => (ItemID.WandofSparking, 0),
				Archetype.Melee => (ItemID.CopperBroadsword, 0),
				_ => (0, 0)
			}
		};

		private static float WeaponRange(Archetype archetype) => archetype switch {
			Archetype.Bow => 28 * 16f,
			Archetype.Gun or Archetype.Launcher => 36 * 16f,
			Archetype.Magic or Archetype.Blowpipe => 22 * 16f,
			_ => 15 * 16f
		};

		// How far off each kind of weapon likes to fight. They shoot the whole time, and will still take a
		// hit where backing off would mean not shooting.
		private static float KiteDistance(Archetype archetype) => archetype switch {
			Archetype.Gun or Archetype.Launcher => 18 * 16f,
			Archetype.Bow or Archetype.Blowpipe => 15 * 16f,
			Archetype.Magic => 12 * 16f,
			Archetype.Thrown => 9 * 16f,
			_ => 0f // melee has to close in
		};

		// Whether getting from one place to the other means going through this enemy
		private static bool Passes(Vector2 from, Vector2 to, NPC enemy) =>
			(enemy.Center.X - from.X) * (enemy.Center.X - to.X) < 0f
			&& Math.Abs(enemy.Center.Y - from.Y) < 4 * 16f && Math.Abs(enemy.Center.Y - to.Y) < 4 * 16f;

		// Enemies close enough to care about, nearest first
		private static List<NPC> Enemies(NPC npc) {
			List<NPC> enemies = Main.npc.Take(Main.maxNPCs)
				.Where(other => other.active && other.damage > 0 && other.CanBeChasedBy(npc)
				&& Math.Abs(other.Center.X - npc.Center.X) < Paths.RangeX * 16
				&& Math.Abs(other.Center.Y - npc.Center.Y) < Paths.RangeY * 16)
			.OrderBy(other => Vector2.DistanceSquared(other.Center, npc.Center))
				.Take(TargetsConsidered)
				.ToList();

			// The marked one goes to the front, and is worth going further for
			if (Orders.Marked is NPC marked && marked.Distance(npc.Center) < MarkedRange) {
				enemies.Remove(marked);
				enemies.Insert(0, marked);
			}
			return enemies;
		}

		private static bool ClearShot(Vector2 eye, NPC enemy) =>
			Collision.CanHitLine(eye, 1, 1, enemy.position, enemy.width, enemy.height);

		// Takes over while there is an enemy that can be got at. Returns false when there is none.
		private bool Fight(NPC npc, Vector2 anchor, float leash) {
			if (ArchetypeOf(npc) == Archetype.None)
				return false;

			List<NPC> enemies = Enemies(npc);
			// The route is shared with following, so leave it alone unless there is a fight
			if (enemies.Count == 0) {
				hasShot = false;
				thinkTicks = 0;
				return false;
			}

			// Only think again while standing on something
			if (--thinkTicks <= 0 && npc.velocity.Y == 0f && Paths.Start(npc) is Point start) {
				thinkTicks = ThinkInterval;
				List<Point> plan = Plan(npc, start, enemies, anchor, leash);
				hasShot = plan != null;
				if (hasShot) {
					route = plan;
					step = 0;
				}
			}

			if (!hasShot)
				return false;

			if (Follow(npc, RunSpeed))
				npc.direction = enemies[0].Center.X < npc.Center.X ? -1 : 1;
			Attack(npc, enemies);
			return true;
		}

		// Attacks without giving up where they are headed
		private void ShootOnTheMove(NPC npc) {
			if (fireCooldown > 0)
				return;

			List<NPC> enemies = Enemies(npc);
			if (enemies.Count > 0)
				Attack(npc, enemies);
		}

		// The route to the best place to attack from, or null if no enemy can be shot from anywhere reachable
		private List<Point> Plan(NPC npc, Point start, List<NPC> enemies, Vector2 anchor, float hold) {
			Archetype archetype = ArchetypeOf(npc);
			bool melee = archetype == Archetype.Melee;
			float range = WeaponRange(archetype);
			float keep = KiteDistance(archetype);
			float safe = melee ? 0f : npc.life < npc.lifeMax / 3 ? Math.Max(RetreatDistance, keep + 3 * 16f) : keep;

			Paths.Map map = Paths.Explore(start);
			Point? best = null;
			float bestScore = float.MaxValue;

			// Only fight from near the commander or their banner, or as near as they can get
			float FromAnchor(Point spot) => Vector2.Distance(Middle(spot), anchor);
			float nearestSpot = map.Spots.Min(entry => FromAnchor(entry.spot));
			float leash = nearestSpot > hold ? nearestSpot + 2 * 16f : hold;
			NPC marked = Orders.Marked;

			foreach ((Point spot, float moves) in map.Spots) {
				// Spots only get costlier from here, so nothing further on can do better
				if (moves >= bestScore)
					break;
				if (FromAnchor(spot) > leash)
					continue;

				var eye = new Vector2(spot.X * 16 + 8, spot.Y * 16 - 6);
				float nearest = enemies.Min(enemy => Vector2.Distance(eye, enemy.Center));
				float score = moves;

				if (melee) {
					score += (enemies[0] == marked ? Vector2.Distance(eye, marked.Center) : nearest) / 16f * 3f;
				}
				else {
					score += Math.Max(0f, safe - nearest) / 16f * 4f + Math.Max(0f, nearest - range * 0.75f) / 32f;
					// Running past an enemy to get distance from it defeats the point
					if (safe > 0f && enemies.Any(enemy => Passes(npc.Center, eye, enemy)))
						score += 30f;
				}

				// Prefer somewhere the marked one can be hit from
				if (!melee && enemies[0] == marked && (Vector2.Distance(eye, marked.Center) >= range || !ClearShot(eye, marked)))
					score += 12f;

				if (score >= bestScore)
					continue;

				bool canAttack = enemies.Any(enemy => Vector2.Distance(eye, enemy.Center) < (melee ? 3 * 16f : range)
					&& ClearShot(eye, enemy));
				// A melee fighter heads for the enemy even before it is within swinging distance
				if (!canAttack && !(melee && enemies.Any(enemy => ClearShot(eye, enemy))))
					continue;

				best = spot;
				bestScore = score;
			}

			return best is Point goal ? map.Route(goal) : null;
		}

		private void Attack(NPC npc, List<NPC> enemies) {
			(int weaponType, int ammoType) = Stock(npc);
			if (fireCooldown > 0 || weaponType == 0)
				return;

			Archetype archetype = ArchetypeOf(npc);
			bool melee = archetype == Archetype.Melee;
			float range = WeaponRange(archetype);
			Vector2 eye = npc.Center - new Vector2(0f, 2f);
			// The marked one is first in the list, so it is picked whenever it can be
			NPC enemy = melee
				? enemies.Find(other => Vector2.Distance(eye, other.Center) < 4 * 16f) ?? enemies[0]
				: enemies.Find(other => Vector2.Distance(eye, other.Center) < range && ClearShot(eye, other));
			if (enemy == null)
				return;

			int direction = enemy.Center.X < npc.Center.X ? -1 : 1;
			if (OwnThrow(npc.type) is Throw thrown) {
				Lob(npc, enemy, thrown);
				npc.direction = npc.spriteDirection = direction;
				fireCooldown = thrown.Interval;
				return;
			}

			Item weapon = ContentSamples.ItemsByType[weaponType];

			if (melee) {
				if (!Slash(npc, weapon, direction))
					return;
			}
			else {
				Shoot(npc, enemy, weapon, ammoType == 0 ? null : ContentSamples.ItemsByType[ammoType]);
			}

			npc.direction = npc.spriteDirection = direction;
			float shotsPerUse = Math.Max(1f, weapon.useAnimation / (float)Math.Max(1, weapon.useTime));
			fireCooldown = Math.Max(2, (int)Math.Round((weapon.useAnimation + weapon.reuseDelay) / shotsPerUse));
		}

		private void Lob(NPC npc, NPC enemy, Throw thrown) {
			Vector2 origin = npc.Center - new Vector2(0f, 2f);
			float reach = Math.Max(200f, NPCID.Sets.DangerDetectRange[npc.type]);
			Vector2 target = enemy.Center - new Vector2(0f, thrown.Lob * MathHelper.Clamp(Vector2.Distance(origin, enemy.Center) / reach, 0f, 1f));
			Vector2 aim = (target - origin).SafeNormalize(Vector2.UnitX);

			int index = Projectile.NewProjectile(npc.GetSource_FromAI(), origin + aim * 12f, aim * thrown.Speed,
				thrown.Projectile, Strength(npc, thrown.Damage), thrown.Knockback, Main.myPlayer);
			Main.projectile[index].npcProj = true;
			Main.projectile[index].noDropItem = true;

			SoundEngine.PlaySound(SoundID.Item1, npc.Center);
			ShotItem = null;
			ShotAim = aim;
			ShotTicks = PoseTicks;
		}

		// As in vanilla the Nurse looks after whoever has lost the most health, here the commander
		// included. It comes before attacking.
		private void Mend(NPC npc) {
			const float Reach = 500f;
			if (npc.type != NPCID.Nurse || fireCooldown > 0)
				return;

			Entity patient = null;
			int most = 0;
			void Consider(Entity other, int missing) {
				if (missing > most && Vector2.Distance(other.Center, npc.Center) < Reach
					&& Collision.CanHitLine(npc.position, npc.width, npc.height, other.position, other.width, other.height)) {
					patient = other;
					most = missing;
				}
			}

			Player commander = Main.LocalPlayer;
			Consider(commander, commander.statLifeMax2 - commander.statLife);
			foreach (NPC other in Main.ActiveNPCs) {
				if (other.townNPC)
					Consider(other, other.lifeMax - other.life);
			}

			if (patient == null)
				return;

			int direction = patient.Center.X < npc.Center.X ? -1 : 1;
			Projectile.NewProjectile(npc.GetSource_FromAI(), npc.Center + new Vector2(direction * 16f, -2f), new Vector2(direction * 4f, -6f),
				ModContent.ProjectileType<MendingSyringe>(), 0, 0f, Main.myPlayer, patient is NPC hurt ? hurt.whoAmI : MendingSyringe.Commander);
			npc.direction = npc.spriteDirection = direction;
			fireCooldown = 60;
		}

		// The Dryad's ward protects friends and harms enemies around her. The game only keeps it up while
		// she is in her casting state, so she is held in that, walking or not, for as long as there are
		// enemies about.
		private void Ward(NPC npc) {
			const float Casting = 14f;
			if (npc.type != NPCID.Dryad || Enemies(npc).Count == 0)
				return;

			npc.ai[0] = Casting;

			// The ward harms over time, not in hits, so it earns by the second while it has hold of an enemy
			if (Main.GameUpdateCount % 60 == 0 && Enemies(npc).Exists(enemy => enemy.HasBuff(BuffID.DryadsWardDebuff)))
				Valor.Gain();

			foreach (Projectile projectile in Main.ActiveProjectiles) {
				if (projectile.type == ProjectileID.DryadsWardCircle && (int)projectile.ai[1] == npc.whoAmI) {
					projectile.Center = npc.Center; // it goes where she goes
					return;
				}
			}

			int index = Projectile.NewProjectile(npc.GetSource_FromAI(), npc.Center, Vector2.Zero, ProjectileID.DryadsWardCircle,
				0, 0f, Main.myPlayer, 0f, npc.whoAmI, npc.townNpcVariationIndex);
			Main.projectile[index].npcProj = true;
		}

		// Weapon and ammo combine as they do for a player with nothing boosting them
		private void Shoot(NPC npc, NPC enemy, Item weapon, Item ammo) {
			Archetype archetype = ArchetypeOf(npc);
			int projectile = ammo == null ? weapon.shoot
				: archetype == Archetype.Launcher ? weapon.shoot + ammo.shoot : ammo.shoot;
			float speed = weapon.shootSpeed + (ammo?.shootSpeed ?? 0f);
			int damage = Strength(npc, weapon.damage + (ammo?.damage ?? 0));
			float knockback = weapon.knockBack + (ammo?.knockBack ?? 0f);

			Vector2 origin = npc.Center - new Vector2(0f, 2f);
			Vector2 target = enemy.Center;

			// Aim a little high for things that drop as they fly
			float flight = Vector2.Distance(origin, target) / Math.Max(1f, speed);
			if (archetype == Archetype.Bow)
				target.Y -= 0.05f * (float)Math.Pow(Math.Max(0f, flight - 15f), 2);
			else if (archetype == Archetype.Thrown)
				target.Y -= 0.2f * (float)Math.Pow(Math.Max(0f, flight - 20f), 2);

			Vector2 aim = (target - origin).SafeNormalize(Vector2.UnitX);
			int index = Projectile.NewProjectile(npc.GetSource_FromAI(), origin + aim * 12f, aim * speed,
				projectile, damage, knockback, Main.myPlayer);
			Main.projectile[index].npcProj = true;
			Main.projectile[index].noDropItem = true;

			if (weapon.UseSound is { } sound)
				SoundEngine.PlaySound(sound, npc.Center);

			if (archetype == Archetype.Thrown) {
				StartSwing(weapon);
			}
			else {
				ShotItem = weapon;
				ShotAim = aim;
				ShotTicks = PoseTicks;
			}
		}

		// Hits everything just in front. Returns false if nothing was in reach.
		private bool Slash(NPC npc, Item weapon, int direction) {
			int width = (int)(weapon.width * weapon.scale) + npc.width / 2;
			var area = new Rectangle(direction > 0 ? (int)npc.Center.X : (int)npc.Center.X - width,
				(int)npc.position.Y - 16, width, npc.height + 24);

			bool hit = false;
			foreach (NPC other in Main.ActiveNPCs) {
				if (other.CanBeChasedBy(npc) && area.Intersects(other.Hitbox)) {
					other.StrikeNPC(other.CalculateHitInfo(Strength(npc, weapon.damage), direction, false, weapon.knockBack));
					Valor.Hit(other);
					hit = true;
				}
			}

			if (hit)
				StartSwing(weapon);
			return hit;
		}

		private void StartSwing(Item item) {
			SwingItem = item;
			SwingTicks = Swing.Duration;
		}

		// The raised weapon
		private void DrawShot(SpriteBatch spriteBatch, NPC npc, Vector2 screenPos, Color light) {
			if (ShotItem == null)
				return; // thrown, so nothing stays in hand
			Main.instance.LoadItem(ShotItem.type);
			Texture2D texture = TextureAssets.Item[ShotItem.type].Value;
			Vector2 position = npc.Center + ShotAim * 10f + new Vector2(0f, npc.gfxOffY) - screenPos;
			spriteBatch.Draw(texture, position, null, light, ShotAim.ToRotation(), texture.Size() / 2f, ShotItem.scale,
				ShotAim.X < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None, 0f);
		}
	}
}
