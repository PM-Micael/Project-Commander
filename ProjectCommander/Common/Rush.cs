using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	// A dash-like burst of speed for the commander and the party: very fast for a moment, then
	// tapering back to normal
	public class Rush : ModPlayer
	{
		private const int BurstTicks = 18; // 0.3 seconds flat out
		private const int Duration = 2 * 60;
		private const float BurstSpeed = 13f; // pixels a tick, where an unequipped player runs at 3
		private const float TaperFrom = 8f;
		private const float TaperTo = 3f;

		private int age = -1; // ticks since it began, or -1
		private int heading;

		public bool Active => age >= 0;

		// How fast it lets everyone go at the moment, or nothing when there is none
		public float Speed =>
			age < 0 ? 0f
			: age < BurstTicks ? BurstSpeed
			: MathHelper.Lerp(TaperFrom, TaperTo, (age - BurstTicks) / (float)(Duration - BurstTicks));

		public void Begin() {
			age = 0;
			// The way being pressed, or else the way faced
			heading = Player.controlRight ? 1 : Player.controlLeft ? -1 : Player.direction;
			SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.5f, Volume = 0.6f }, Player.Center);
		}

		public override void OnEnterWorld() => age = -1;

		public override void PostUpdateRunSpeeds() {
			if (!Active)
				return;

			float speed = Speed;
			if (age < BurstTicks) {
				// Thrown forward whatever the keys say, which is what makes it feel like a dash
				Player.velocity.X = heading * speed;
				Player.maxRunSpeed = Player.accRunSpeed = speed;
			}
			else {
				Player.maxRunSpeed = Math.Max(Player.maxRunSpeed, speed);
				Player.accRunSpeed = Math.Max(Player.accRunSpeed, speed);
				if (Math.Abs(Player.velocity.X) > Player.maxRunSpeed)
					Player.velocity.X = Math.Sign(Player.velocity.X) * Player.maxRunSpeed;
			}
		}

		public override void PostUpdate() {
			if (!Active)
				return;

			if (Main.rand.NextBool(age < BurstTicks ? 1 : 4))
				Dust.NewDust(Player.position, Player.width, Player.height, DustID.GoldFlame, -Player.velocity.X * 0.3f, 0f);

			if (++age >= Duration || Player.dead)
				age = -1;
		}
	}
}
