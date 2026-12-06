using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Content;

namespace TBARX.Common;

public enum Msg : byte
{
	PlayerSync,
	SkillPress,
	TsBegin,
	TsEndMine,
	TsAdd,
	TsRemove,
	TsGlobalEnd,
	TsState,
	CutDo,
	CutCancel,
	WebSpawn,
	WebBreak,
	AwardTag,
	GiveStand,
	Awaken,
	ParryDo,
	DashPin,
	DashAim,
	Burn,
	MagiCross,
	TpGo,
	ThreadJump,
	CmdPerm,
	PermSet,
	AdminSet,
	AdminAck,
	Bleed,
	BlockCounter,
}

public static class Net
{
	public static bool MP => Main.netMode != NetmodeID.SinglePlayer;
	public static bool Server => Main.netMode == NetmodeID.Server;
	public static bool Client => Main.netMode == NetmodeID.MultiplayerClient;
	public static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

	public static ModPacket Packet(Msg m)
	{
		var p = ModContent.GetInstance<TBARXMod>().GetPacket();
		p.Write((byte)m);
		return p;
	}

	public static void WriteColor(BinaryWriter w, Color c) { w.Write(c.R); w.Write(c.G); w.Write(c.B); }
	public static Color ReadColor(BinaryReader r) => new(r.ReadByte(), r.ReadByte(), r.ReadByte());

	public static void SendSkillPress(int player, int slot)
	{
		if (!MP) return;
		var p = Packet(Msg.SkillPress); p.Write((byte)player); p.Write((byte)slot); p.Send();
	}

	public static void SendCutDo(int player, int target, int side, Vector2 standPos, Vector2 from, Vector2 to)
	{
		if (!MP) return;
		var p = Packet(Msg.CutDo); p.Write((byte)player); p.Write((short)target); p.Write((sbyte)side); p.WriteVector2(standPos); p.WriteVector2(from); p.WriteVector2(to); p.Send();
	}

	public static void SendBlockCounter(int player, int npc, int step)
	{
		if (!MP) return;
		var p = Packet(Msg.BlockCounter); p.Write((byte)player); p.Write((short)npc); p.Write((byte)step); p.Send();
	}

	public static void SendTpGo(int player)
	{
		if (!MP) return;
		var p = Packet(Msg.TpGo); p.Write((byte)player); p.Send();
	}

	public static void SendCutCancel(int player)
	{
		if (!MP) return;
		var p = Packet(Msg.CutCancel); p.Write((byte)player); p.Send();
	}

	public static void SendBleed(int npc, int dmg, int owner)
	{
		if (!MP) return;
		var p = Packet(Msg.Bleed); p.Write((short)npc); p.Write(dmg); p.Write((byte)owner); p.Send();
	}

	public static void SendBurn(int npc, int dmg, int owner)
	{
		if (!MP) return;
		var p = Packet(Msg.Burn); p.Write((short)npc); p.Write(dmg); p.Write((byte)owner); p.Send();
	}

	public static void SendThreadJump(int player)
	{
		if (!MP) return;
		var p = Packet(Msg.ThreadJump); p.Write((byte)player); p.Send();
	}

	public static void SendMagiCross(int player, bool go, Vector2 pos)
	{
		if (!MP) return;
		var p = Packet(Msg.MagiCross); p.Write((byte)player); p.Write(go); p.WriteVector2(pos); p.Send();
	}

	public static void SendParryDo(int player, int target)
	{
		if (!MP) return;
		var p = Packet(Msg.ParryDo); p.Write((byte)player); p.Write((short)target); p.Send();
	}

	public static void SendDashAim(int player, Vector2 dir)
	{
		if (!MP) return;
		var p = Packet(Msg.DashAim); p.Write((byte)player); p.WriteVector2(dir); p.Send();
	}

	public static void SendDashPin(int player, List<int> npcs, int ticks, byte style = 0)
	{
		if (!MP) return;
		var p = Packet(Msg.DashPin); p.Write((byte)player); p.Write((short)ticks); p.Write((byte)npcs.Count);
		foreach (int i in npcs) p.Write((short)i);
		p.Write(style);
		p.Send();
	}

	public static void SendAwaken(int player, StandId id)
	{
		if (!MP) return;
		var p = Packet(Msg.Awaken); p.Write((byte)player); p.Write((byte)id); p.Send();
	}

	public static void SyncTeleport(Player p, int style = 1)
	{
		if (Client) NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI, p.position.X, p.position.Y, style);
	}

	public static void Handle(BinaryReader r, int whoAmI)
	{
		Msg m = (Msg)r.ReadByte();
		switch (m)
		{
			case Msg.PlayerSync:
			{
				byte who = r.ReadByte();
				var sp = Main.player[who].GetModPlayer<StandPlayer>();
				sp.ReadSync(r);
				if (Server) sp.SyncPlayer(-1, who, false);
				break;
			}
			case Msg.SkillPress:
			{
				byte who = r.ReadByte(); byte slot = r.ReadByte();
				if (Server) { var p = Packet(Msg.SkillPress); p.Write(who); p.Write(slot); p.Send(-1, whoAmI); }
				var sp = Main.player[who].GetModPlayer<StandPlayer>();
				sp.RemotePress(slot);
				break;
			}
			case Msg.TsBegin:
			{
				byte who = r.ReadByte(); Color tint = ReadColor(r); int cast = r.ReadInt32();
				if (Server) TimeStopSystem.AuthorityBegin(who, tint, cast);
				break;
			}
			case Msg.TsEndMine:
			{
				byte who = r.ReadByte();
				if (Server) TimeStopSystem.AuthorityEnd(who);
				break;
			}
			case Msg.TsAdd:
			{
				byte who = r.ReadByte(); Color tint = ReadColor(r); int cast = r.ReadInt32(); bool initial = r.ReadBoolean();
				TimeStopSystem.AddStopperLocal(who, tint, cast, initial);
				break;
			}
			case Msg.TsRemove:
			{
				byte who = r.ReadByte();
				TimeStopSystem.RemoveStopperLocal(who);
				break;
			}
			case Msg.TsGlobalEnd:
			{
				byte last = r.ReadByte(); Color tint = ReadColor(r);
				int n = r.ReadInt16();
				var bursts = new List<(int npc, int dmg)>(n);
				for (int i = 0; i < n; i++) bursts.Add((r.ReadInt16(), r.ReadInt32()));
				TimeStopSystem.GlobalEndLocal(last, tint, bursts);
				break;
			}
			case Msg.TsState:
				TimeStopSystem.ReadState(r);
				break;
			case Msg.CutDo:
			{
				byte who = r.ReadByte(); short target = r.ReadInt16(); sbyte side = r.ReadSByte(); Vector2 pos = r.ReadVector2(); Vector2 from = r.ReadVector2(); Vector2 to = r.ReadVector2();
				if (Server) { var p = Packet(Msg.CutDo); p.Write(who); p.Write(target); p.Write(side); p.WriteVector2(pos); p.WriteVector2(from); p.WriteVector2(to); p.Send(-1, whoAmI); }
				Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteCutDo(target, side, pos, from, to);
				break;
			}
			case Msg.CutCancel:
			{
				byte who = r.ReadByte();
				if (Server) { var p = Packet(Msg.CutCancel); p.Write(who); p.Send(-1, whoAmI); }
				Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteCutCancel();
				break;
			}
			case Msg.WebSpawn:
				HierophantWeb.ReadSpawn(r, whoAmI);
				break;
			case Msg.WebBreak:
				HierophantWeb.ReadBreak(r, whoAmI);
				break;
			case Msg.AwardTag:
			{
				string tag = r.ReadString();
				BossTracker.ReceiveAward(tag);
				break;
			}
			case Msg.GiveStand:
			{
				byte target = r.ReadByte(); byte stand = r.ReadByte(); string from = r.ReadString();
				if (Server) { if (!TBARX.Common.CmdPerm.ServerAllowed(whoAmI)) break; var p = Packet(Msg.GiveStand); p.Write(target); p.Write(stand); p.Write(from); p.Send(target); }
				else if (target == Main.myPlayer) Main.LocalPlayer.GetModPlayer<StandPlayer>().ReceiveStand((StandId)stand, from);
				break;
			}
			case Msg.ParryDo:
			{
				byte who = r.ReadByte(); short target = r.ReadInt16();
				if (Server) { var p = Packet(Msg.ParryDo); p.Write(who); p.Write(target); p.Send(-1, whoAmI); }
				Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteParryDo(target);
				break;
			}
			case Msg.Bleed:
			{
				short npc = r.ReadInt16(); int dmg = r.ReadInt32(); byte owner = r.ReadByte();
				if (Server) { var p = Packet(Msg.Bleed); p.Write(npc); p.Write(dmg); p.Write(owner); p.Send(-1, whoAmI); }
				if (npc >= 0 && npc < Main.maxNPCs) KcBleed.Apply(Main.npc[npc], dmg, owner, false);
				break;
			}
			case Msg.Burn:
			{
				short npc = r.ReadInt16(); int dmg = r.ReadInt32(); byte owner = r.ReadByte();
				if (Server) { var p = Packet(Msg.Burn); p.Write(npc); p.Write(dmg); p.Write(owner); p.Send(-1, whoAmI); }
				if (npc >= 0 && npc < Main.maxNPCs) MagiBurn.Apply(Main.npc[npc], dmg, owner, false);
				break;
			}
			case Msg.CmdPerm:
			{
				byte flags = r.ReadByte();
				if (!Server) TBARX.Common.CmdPerm.ReceiveFlags(flags);
				break;
			}
			case Msg.PermSet:
			{
				byte op = r.ReadByte(); string name = r.ReadString();
				if (Server) TBARX.Common.CmdPerm.HandleRequest(whoAmI, op, name);
				break;
			}
			case Msg.AdminSet:
			{
				byte target = r.ReadByte(); byte op = r.ReadByte(); int value = r.ReadInt32(); byte from = r.ReadByte();
				if (Server) TBARX.Common.CmdPerm.ServerAdminSet(whoAmI, target, op, value);
				else TBARX.Common.CmdPerm.ReceiveAdminSet(from, op, value);
				break;
			}
			case Msg.AdminAck:
			{
				byte to = r.ReadByte(); byte op = r.ReadByte(); int result = r.ReadInt32();
				if (Server) { var p = Packet(Msg.AdminAck); p.Write((byte)whoAmI); p.Write(op); p.Write(result); p.Send(to); }
				else TBARX.Common.CmdPerm.ReceiveAck(to, op, result);
				break;
			}
			case Msg.ThreadJump:
			{
				byte who = r.ReadByte();
				if (Server) { var p = Packet(Msg.ThreadJump); p.Write(who); p.Send(-1, whoAmI); }
				else if (who < Main.maxPlayers && who != Main.myPlayer) HgThreadJump.Play(Main.player[who]);
				break;
			}
			case Msg.BlockCounter:
			{
				byte who = r.ReadByte(); short npc = r.ReadInt16(); byte step = r.ReadByte();
				if (Server) { var p = Packet(Msg.BlockCounter); p.Write(who); p.Write(npc); p.Write(step); p.Send(-1, whoAmI); }
				if (who < Main.maxPlayers && who != Main.myPlayer) Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.TryBlockCounter(npc, step, true);
				break;
			}
			case Msg.TpGo:
			{
				byte who = r.ReadByte();
				if (Server) { var p = Packet(Msg.TpGo); p.Write(who); p.Send(-1, whoAmI); }
				Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteTpGo();
				break;
			}
			case Msg.MagiCross:
			{
				byte who = r.ReadByte(); bool go = r.ReadBoolean(); Vector2 pos = r.ReadVector2();
				if (Server) { var p = Packet(Msg.MagiCross); p.Write(who); p.Write(go); p.WriteVector2(pos); p.Send(-1, whoAmI); }
				Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteMagiCross(go, pos);
				break;
			}
			case Msg.DashAim:
			{
				byte who = r.ReadByte(); Vector2 dir = r.ReadVector2();
				if (Server) { var p = Packet(Msg.DashAim); p.Write(who); p.WriteVector2(dir); p.Send(-1, whoAmI); }
				Main.player[who].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteDashAim(dir);
				break;
			}
			case Msg.DashPin:
			{
				byte who = r.ReadByte(); short ticks = r.ReadInt16(); byte n = r.ReadByte();
				var ids = new List<int>(n);
				for (int i = 0; i < n; i++) ids.Add(r.ReadInt16());
				byte style = r.ReadByte();
				if (Server)
				{
					var p = Packet(Msg.DashPin); p.Write(who); p.Write(ticks); p.Write(n);
					foreach (int i in ids) p.Write((short)i);
					p.Write(style);
					p.Send(-1, whoAmI);
				}
				ChariotCut.PinAll(ids, ticks, style);
				break;
			}
			case Msg.Awaken:
			{
				byte who = r.ReadByte(); byte stand = r.ReadByte();
				if (Server) { var p = Packet(Msg.Awaken); p.Write(who); p.Write(stand); p.Send(-1, whoAmI); }
				else StandPlayer.AwakenFx(Main.player[who], (StandId)stand);
				break;
			}
		}
	}
}
