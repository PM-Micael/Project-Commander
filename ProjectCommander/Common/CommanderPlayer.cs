using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	public class CommanderPlayer : ModPlayer
	{
		// How many can follow. Accessories and armour add to it from their own update hooks.
		public int PartySlots = 1;

		// What the uniform adds to every party member
		public float AllyDamage;
		public int AllyDefense;

		public override void ResetEffects() {
			PartySlots = 1;
			AllyDamage = 0f;
			AllyDefense = 0;
		}
	}
}
