using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Buffs
{
	// On the commander while the horn's call lasts. The party reads it for their bonus.
	public class BattleCry : ModBuff
	{
		public const float Damage = 1.2f;
		public const int Defense = 5;

		public override string Texture => "Terraria/Images/Buff_" + BuffID.Wrath;

		public override void SetStaticDefaults() => Main.buffNoSave[Type] = true;
	}

	// Until the horn can be blown again
	public class HornWinded : ModBuff
	{
		public override string Texture => "Terraria/Images/Buff_" + BuffID.Silenced;

		public override void SetStaticDefaults() {
			Main.debuff[Type] = true;
			BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
		}
	}
}
