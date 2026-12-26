using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	// One Valor for each thing a party member does: a hit on an enemy, a heal, or a second of warding
	public static class Valor
	{
		public static void Gain() {
			CommanderPlayer commander = Main.LocalPlayer.GetModPlayer<CommanderPlayer>();
			commander.Valor = Math.Min(commander.MaxValor, commander.Valor + 1);
		}

		// Target dummies and critters would make it free
		public static void Hit(NPC target) {
			if (target.type != NPCID.TargetDummy && !target.friendly && target.lifeMax > 5)
				Gain();
		}
	}

	// Follows the party's projectiles so their hits count, along with anything those break into
	public class ValorShots : GlobalProjectile
	{
		private bool fromParty;

		public override bool InstancePerEntity => true;

		public override void OnSpawn(Projectile projectile, IEntitySource source) {
			fromParty = source switch {
				EntitySource_Parent { Entity: NPC npc } => npc.townNPC && Roster.Serving(npc.type),
				EntitySource_Parent { Entity: Projectile parent } => parent.TryGetGlobalProjectile(out ValorShots shot) && shot.fromParty,
				_ => false
			};
		}

		public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone) {
			if (fromParty)
				Valor.Hit(target);
		}
	}
}
