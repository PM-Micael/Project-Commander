using Microsoft.Xna.Framework;
using ProjectCommander.Common;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Projectiles
{
	// The Nurse's healing syringe. The vanilla one only reaches town NPCs; this one can reach the
	// commander too.
	public class MendingSyringe : ModProjectile
	{
		public const int Commander = -1; // as the target, in place of an NPC's number
		private const int Heal = 20; // as much as the vanilla syringe

		public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.NurseSyringeHeal;

		public override void SetDefaults() {
			Projectile.width = Projectile.height = 10;
			Projectile.scale = 0.8f;
			Projectile.tileCollide = false;
			Projectile.timeLeft = 120;
		}

		public override void AI() {
			int index = (int)Projectile.ai[0];
			Entity target = index == Commander ? Main.player[Projectile.owner] : Main.npc[index];
			if (!target.active || (target is Player fallen && fallen.dead)) {
				Projectile.Kill();
				return;
			}

			Vector2 towards = (target.Center - Projectile.Center).SafeNormalize(-Vector2.UnitY) * 10f;
			Projectile.velocity = Vector2.Lerp(Projectile.velocity, towards, 0.12f);
			Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

			if (!Projectile.Hitbox.Intersects(target.Hitbox) || Projectile.owner != Main.myPlayer)
				return;

			if (target is Player commander) {
				int missing = System.Math.Min(Heal, commander.statLifeMax2 - commander.statLife);
				if (missing > 0) {
					commander.Heal(missing);
					Valor.Gain();
				}
			}
			else if (target is NPC ally) {
				int amount = System.Math.Min(Heal, ally.lifeMax - ally.life);
				if (amount > 0) {
					ally.life += amount;
					ally.HealEffect(amount);
					Valor.Gain();
				}
			}
			Projectile.Kill();
		}
	}
}
