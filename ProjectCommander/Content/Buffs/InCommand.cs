using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Buffs
{
	// Marks the player as a commander. The party only takes to the field for one.
	public class InCommand : ModBuff
	{
		public override string Texture => "Terraria/Images/Buff_" + BuffID.Battle;

		public override void SetStaticDefaults() {
			Main.buffNoTimeDisplay[Type] = true;
			Main.buffNoSave[Type] = true;
		}
	}
}
