using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GachaManager : ILoadable
{
	private class GachaWeightPair
	{
		public string name;

		public int weight;

		public GachaWeightPair(string n, int w)
		{
			name = n;
			weight = w;
		}
	}

	private class GachaWeightTable
	{
		public int totalWeight;

		public List<GachaWeightPair> weights = new List<GachaWeightPair>();

		public void Add(string name, int weight)
		{
			totalWeight += weight;
			weights.Add(new GachaWeightPair(name, totalWeight));
		}

		public string Pick()
		{
			int rnum = UnityEngine.Random.Range(0, totalWeight) + 1;
			GachaWeightPair gachaWeightPair = weights.Find((GachaWeightPair p) => rnum <= p.weight);
			if (gachaWeightPair == null)
			{
				return null;
			}
			return gachaWeightPair.name;
		}
	}

	private class GachaScheme
	{
		public DateTime start;

		public DateTime end;

		public bool isPremium;

		public int coins;

		public int gems;

		public string party;

		public List<string> columns;
	}

	public const string CardStandardGachaColumn = "DailyGiftStandard";

	public const string CardGoldGachaColumn = "DailyGiftGold";

	public const string CardObsidianGachaColumn = "DailyGiftObsidian";

	public const string CardHalloweenGachaColumn = "DailyGiftHalloween";

	private Dictionary<string, Dictionary<string, int>> weightDict;

	private List<GachaScheme> schemes;

	private Dictionary<string, PartyInfo> parties;

	private GachaWeightTable currNormalWeights;

	private GachaWeightTable currPremiumWeights;

	private GachaWeightTable DailyGiftNormal;

	private GachaWeightTable DailyGiftGold;

	private GachaWeightTable DailyGiftObsidian;

	private static GachaManager instance;

	public static GachaManager Instance
	{
		get
		{
			if (instance == null)
			{
				instance = new GachaManager();
			}
			return instance;
		}
	}

	public IEnumerator Load()
	{
		Dictionary<string, object>[] data = SQUtils.ReadJSONData("db_GachaWeights.json");
		if (LoadingManager.ShouldYield())
		{
			yield return null;
		}
		weightDict = new Dictionary<string, Dictionary<string, int>>();
		Dictionary<string, object>[] array = data;
		foreach (Dictionary<string, object> dict in array)
		{
			string cardID = TFUtils.LoadNullableString(dict, "CardID");
			if (string.IsNullOrEmpty(cardID) || weightDict.ContainsKey(cardID))
			{
				continue;
			}
			Dictionary<string, int> cardDict = new Dictionary<string, int>();
			weightDict.Add(cardID, cardDict);
			foreach (string key in dict.Keys)
			{
				if (!(key != "CardID") || !(key != "Quality"))
				{
					continue;
				}
				if (key == "Quality")
				{
					switch (TFUtils.LoadString(dict, key))
					{
					case "Gold":
						cardDict.Add(key, 1);
						break;
					default:
						cardDict.Add(key, 0);
						break;
					}
				}
				else
				{
					int value = TFUtils.LoadInt(dict, key, 0);
					cardDict.Add(key, value);
				}
			}
			if (LoadingManager.ShouldYield())
			{
				yield return null;
			}
		}
		data = SQUtils.ReadJSONData("db_GachaSchedule.json");
		if (LoadingManager.ShouldYield())
		{
			yield return null;
		}
		schemes = new List<GachaScheme>();
		Dictionary<string, object>[] array2 = data;
		foreach (Dictionary<string, object> dict2 in array2)
		{
			string stime = TFUtils.LoadNullableString(dict2, "StartDate");
			string etime = TFUtils.LoadNullableString(dict2, "EndDate");
			GachaScheme newScheme = new GachaScheme();
			if (SQUtils.StringEqual(stime.ToLower(), "default"))
			{
				newScheme.start = DateTime.MinValue;
				newScheme.end = DateTime.MaxValue;
			}
			else
			{
				newScheme.start = AnnualEvents.ChestTime(stime);
				newScheme.end = AnnualEvents.ChestTime(etime);
			}
			newScheme.isPremium = SQUtils.StringEqual("premium", TFUtils.LoadString(dict2, "ChestType", string.Empty).ToLower());
			newScheme.coins = TFUtils.LoadInt(dict2, "Coins", 0);
			newScheme.gems = TFUtils.LoadInt(dict2, "Gems", 0);
			newScheme.party = TFUtils.LoadString(dict2, "Party", string.Empty);
			if (ThorProfile.LocalPlay && newScheme.start != DateTime.MinValue)
				newScheme.end = LocalFestivalEnd(newScheme.party, newScheme.end);
			newScheme.columns = new List<string>();
			for (int i = 1; i <= 10; i++)
			{
				string newCol = TFUtils.TryLoadString(dict2, "Weight" + i);
				if (string.IsNullOrEmpty(newCol))
				{
					break;
				}
				newScheme.columns.Add(newCol);
			}
			schemes.Add(newScheme);
			if (LoadingManager.ShouldYield())
			{
				yield return null;
			}
		}
		schemes.Sort(delegate(GachaScheme a, GachaScheme b)
		{
			double totalSeconds = (a.end - a.start - (b.end - b.start)).TotalSeconds;
			if (totalSeconds > 0.0)
			{
				return 1;
			}
			return (totalSeconds < 0.0) ? (-1) : 0;
		});
		data = SQUtils.ReadJSONData("db_Party.json");
		if (LoadingManager.ShouldYield())
		{
			yield return null;
		}
		parties = new Dictionary<string, PartyInfo>();
		Dictionary<string, object>[] array3 = data;
		foreach (Dictionary<string, object> dict3 in array3)
		{
			PartyInfo partyInfo = new PartyInfo
			{
				id = (string)dict3["ID"],
				gachaId = (string)dict3["SchemeName"],
				title = (string)dict3["Title"],
				description = (string)dict3["Description"]
			};
			parties.Add(partyInfo.id, partyInfo);
			// The spring Sand and autumn Rare rows name each other's weight
			// column. PickPremium(party) uses the party table. Use the same
			// mapping when the player opens a chest via the generic path.
			if (ThorProfile.LocalPlay && !string.IsNullOrEmpty(partyInfo.gachaId))
			{
				foreach (var scheme in schemes)
				{
					if (scheme.isPremium && scheme.start.Year == 2024 &&
						scheme.party == partyInfo.id && scheme.columns.Count == 1)
						scheme.columns[0] = partyInfo.gachaId;
				}
			}
			if (LoadingManager.ShouldYield())
			{
				yield return null;
			}
		}
	}

	public void Destroy()
	{
		instance = null;
	}

	private static DateTime LocalFestivalEnd(string party, DateTime end)
	{
		// End dates are exclusive in local time. Never shorten a longer event.
		if (!AnnualEvents.IsFestival(party)) return end;
		var throughHoliday = party == "party_holiday"
			? new DateTime(end.Year, 12, 26, 0, 0, 0, end.Kind)
			: new DateTime(end.Year, 11, 1, 0, 0, 0, end.Kind);
		return end < throughHoliday ? throughHoliday : end;
	}

	private GachaScheme GetCurrentScheme(bool forPremiumChest)
	{
		if (schemes == null) return null;
		var now = TFUtils.ServerTime;
		bool local = ThorProfile.LocalPlay;
		GachaScheme fallback = null, best = null;
		DateTime bestStart = DateTime.MinValue, bestEnd = DateTime.MinValue;
		foreach (var plan in schemes)
		{
			if (plan.isPremium != forPremiumChest) continue;
			if (plan.start == DateTime.MinValue)
			{
				fallback = plan;
				continue;
			}

			// Authored dates take priority over the repeating calendar. All local
			// windows are half-open, including exactly midnight on the last day.
			if (now >= plan.start && (local ? now < plan.end : now <= plan.end)) return plan;
			if (!local || !forPremiumChest || string.IsNullOrEmpty(plan.party)) continue;

			DateTime start, end;
			if (!AnnualEvents.RepeatChest(plan.start, plan.end, now, out start, out end)) continue;
			// The January Swamp and Rare events interrupt December's Obsidian
			// event. As soon as the shorter event ends, the other is active again.
			if (best == null || start > bestStart)
			{
				best = plan;
				bestStart = start;
				bestEnd = end;
			}
		}
		if (best == null) return fallback;
		return new GachaScheme { start = bestStart, end = bestEnd, party = best.party,
			isPremium = true, coins = best.coins, gems = best.gems, columns = best.columns };
	}

	private void RecalculateWeights(bool forPremiumChest)
	{
		GachaScheme currentScheme = GetCurrentScheme(forPremiumChest);
		GachaWeightTable gachaWeightTable = new GachaWeightTable();
		foreach (KeyValuePair<string, Dictionary<string, int>> item in weightDict)
		{
			if (SQUtils.StartsWith(item.Key, "leader_") && LeaderManager.Instance.AlreadyOwned(item.Key))
			{
				continue;
			}
			int num = 0;
			foreach (string column in currentScheme.columns)
			{
				if (item.Value.ContainsKey(column))
				{
					num += item.Value[column];
				}
			}
			if (num > 0)
			{
				gachaWeightTable.Add(item.Key, num);
			}
		}
		// Keep normal odds and event bonuses. A missing or zero-weight playable
		// card receives the smallest positive weight, even outside its season.
		if (!forPremiumChest && ThorProfile.LocalPlay)
		{
			var available = new HashSet<string>(StringComparer.Ordinal);
			foreach (var entry in gachaWeightTable.weights) available.Add(entry.name);
			foreach (var form in CardDataManager.Instance.GetCards())
				if (available.Add(form.ID)) gachaWeightTable.Add(form.ID, 1);
		}
		if (forPremiumChest)
		{
			currPremiumWeights = gachaWeightTable;
		}
		else
		{
			currNormalWeights = gachaWeightTable;
		}
	}

	private void RecalculateWeightsForParty(string party, bool forPremiumChest)
	{
		GachaWeightTable gachaWeightTable = new GachaWeightTable();
		foreach (KeyValuePair<string, Dictionary<string, int>> item in weightDict)
		{
			if (!SQUtils.StartsWith(item.Key, "leader_") || !LeaderManager.Instance.AlreadyOwned(item.Key))
			{
				int num = (item.Value.ContainsKey(party) ? item.Value[party] : 0);
				if (num > 0)
				{
					gachaWeightTable.Add(item.Key, num);
				}
			}
		}
		if (forPremiumChest)
		{
			currPremiumWeights = gachaWeightTable;
		}
		else
		{
			currNormalWeights = gachaWeightTable;
		}
	}

	private void RecalculateWeightsForDailyGift(Quality aQuality)
	{
		string key = "DailyGift" + aQuality;
		GachaWeightTable gachaWeightTable = new GachaWeightTable();
		foreach (KeyValuePair<string, Dictionary<string, int>> item in weightDict)
		{
			if (!SQUtils.StartsWith(item.Key, "leader_") || !LeaderManager.Instance.AlreadyOwned(item.Key))
			{
				int num = (item.Value.ContainsKey(key) ? (num = item.Value[key]) : 0);
				if (num > 0)
				{
					gachaWeightTable.Add(item.Key, num);
				}
			}
		}
		switch (aQuality)
		{
		case Quality.Obsidian:
			DailyGiftObsidian = gachaWeightTable;
			break;
		case Quality.Gold:
			DailyGiftGold = gachaWeightTable;
			break;
		default:
			DailyGiftNormal = gachaWeightTable;
			break;
		}
	}

	public void GetChestCost(bool forPremiumChest, ref int coins, ref int gems)
	{
		GachaScheme currentScheme = GetCurrentScheme(forPremiumChest);
		if (currentScheme != null)
		{
			coins = currentScheme.coins;
			gems = currentScheme.gems;
		}
		else
		{
			coins = 0;
			gems = 0;
		}
	}

	public string PickDailyGift(Quality aQuality)
	{
		RecalculateWeightsForDailyGift(aQuality);
		switch (aQuality)
		{
		case Quality.Obsidian:
			return DailyGiftObsidian.Pick();
		case Quality.Gold:
			return DailyGiftGold.Pick();
		default:
			return DailyGiftNormal.Pick();
		}
	}

	public string PickColumn(string columnName)
	{
		GachaWeightTable gachaWeightTable = new GachaWeightTable();
		foreach (KeyValuePair<string, Dictionary<string, int>> item in weightDict)
		{
			if (!SQUtils.StartsWith(item.Key, "leader_") || !LeaderManager.Instance.AlreadyOwned(item.Key))
			{
				int num = (item.Value.ContainsKey(columnName) ? item.Value[columnName] : 0);
				if (num > 0)
				{
					gachaWeightTable.Add(item.Key, num);
				}
			}
		}
		return gachaWeightTable.Pick();
	}

	public string PickPremium()
	{
		RecalculateWeights(true);
		string text = currPremiumWeights.Pick();
		if (text == null)
		{
			string text2 = "badpremgatcha";
			string text3 = "Bad premium gatcha - scheme: ";
			GachaScheme currentScheme = GetCurrentScheme(true);
			if (currentScheme != null)
			{
				foreach (string column in currentScheme.columns)
				{
					text3 = text3 + column + " ";
					text2 = text2 + "_" + column;
				}
			}
			else
			{
				text3 += "null ";
			}
			GachaWeightTable gachaWeightTable = currPremiumWeights;
			string text4 = text3;
			text3 = text4 + "weight: " + gachaWeightTable.totalWeight + " [" + gachaWeightTable.weights.Count + "] ";
			if (gachaWeightTable.weights.Count > 0)
			{
				text3 = text3 + "last weight: " + gachaWeightTable.weights[gachaWeightTable.weights.Count - 1].weight;
			}
			CrashAnalytics.LogException(new Exception(text3));
			Singleton<AnalyticsManager>.Instance.LogDebug(text2, gachaWeightTable.weights.Count);
			CrashAnalytics.LogBreadcrumb("Null premium gacha replace");
		}
		if (text == null)
		{
			text = PickNormal();
		}
		return text;
	}

	public string PickPremium(string party)
	{
		RecalculateWeightsForParty(party, true);
		string text = currPremiumWeights.Pick();
		if (text == null)
		{
			string text2 = "badpremgatcha_party" + party;
			string text3 = "Bad party premium gatcha - party: " + party + " scheme: ";
			GachaScheme currentScheme = GetCurrentScheme(true);
			if (currentScheme != null)
			{
				foreach (string column in currentScheme.columns)
				{
					text3 = text3 + column + " ";
					text2 = text2 + "_" + column;
				}
			}
			else
			{
				text3 += "null ";
			}
			GachaWeightTable gachaWeightTable = currPremiumWeights;
			string text4 = text3;
			text3 = text4 + "weight: " + gachaWeightTable.totalWeight + " [" + gachaWeightTable.weights.Count + "] ";
			if (gachaWeightTable.weights.Count > 0)
			{
				text3 = text3 + "last weight: " + gachaWeightTable.weights[gachaWeightTable.weights.Count - 1].weight;
			}
			CrashAnalytics.LogException(new Exception(text3));
			Singleton<AnalyticsManager>.Instance.LogDebug(text2, gachaWeightTable.weights.Count);
			CrashAnalytics.LogBreadcrumb("Null premium party gacha replace");
		}
		if (text == null)
		{
			text = PickNormal();
		}
		return text;
	}

	// This filter belongs only to paid normal chests. Premium fallbacks,
	// calendar cards and key rewards keep their independent tables.
	private GachaWeightTable CoinChestPool(PlayerDeckManager deck, out bool complete)
	{
		complete = false;
		if (!ThorProfile.LocalPlay || deck == null || deck.Inventory == null ||
			!CardDataManager.Instance.Loaded || GetCurrentScheme(false) == null) return null;
		var owned = new HashSet<string>(StringComparer.Ordinal);
		foreach (var card in deck.Inventory)
			if (card != null && card.Form != null) owned.Add(card.Form.ID);

		RecalculateWeights(false);
		var full = new GachaWeightTable();
		var missing = new GachaWeightTable();
		int previous = 0;
		foreach (var row in currNormalWeights.weights)
		{
			// The source stores cumulative totals. Retain each card's own odds,
			// including the minimum weight assigned to out-of-season cards.
			int weight = row.weight - previous;
			previous = row.weight;
			if (weight <= 0 || SQUtils.StartsWith(row.name, "leader_") ||
				CardDataManager.Instance.GetCard(row.name, false) == null) continue;
			full.Add(row.name, weight);
			if (!owned.Contains(row.name)) missing.Add(row.name, weight);
		}
		complete = missing.totalWeight == 0 && full.totalWeight > 0;
		return complete ? full : missing;
	}

	internal string PickCoinChest(PlayerDeckManager deck, out bool complete)
	{
		var pool = CoinChestPool(deck, out complete);
		return pool != null && pool.totalWeight > 0 ? pool.Pick() : null;
	}

	internal bool CanAwardCoinChest(PlayerDeckManager deck, string id, bool completeAtOffer)
	{
		bool complete;
		var pool = CoinChestPool(deck, out complete);
		return pool != null && complete == completeAtOffer && pool.weights.Exists(row => row.name == id);
	}

	internal bool PremiumGuaranteesThreeStars(PartyInfo party)
	{
		if (party == null) RecalculateWeights(true);
		else RecalculateWeightsForParty(party.gachaId, true);
		if (currPremiumWeights.totalWeight == 0) return false;
		foreach (var entry in currPremiumWeights.weights)
		{
			var form = CardDataManager.Instance.GetCard(entry.name, false);
			if (form == null || form.Rarity < 3) return false;
		}
		return true;
	}

	public string PickNormal()
	{
		RecalculateWeights(false);
		string text = currNormalWeights.Pick();
		if (text == null)
		{
			string text2 = "badnormgatcha";
			string text3 = "Bad normal gatcha - scheme: ";
			GachaScheme currentScheme = GetCurrentScheme(true);
			if (currentScheme != null)
			{
				foreach (string column in currentScheme.columns)
				{
					text3 = text3 + column + " ";
					text2 = text2 + "_" + column;
				}
			}
			else
			{
				text3 += "null ";
			}
			GachaWeightTable gachaWeightTable = currNormalWeights;
			string text4 = text3;
			text3 = text4 + "weight: " + gachaWeightTable.totalWeight + " [" + gachaWeightTable.weights.Count + "] ";
			if (gachaWeightTable.weights.Count > 0)
			{
				text3 = text3 + "last weight: " + gachaWeightTable.weights[gachaWeightTable.weights.Count - 1].weight;
			}
			CrashAnalytics.LogException(new Exception(text3));
			Singleton<AnalyticsManager>.Instance.LogDebug(text2, gachaWeightTable.weights.Count);
			CrashAnalytics.LogBreadcrumb("Null premium party gacha replace");
		}
		return text;
	}

	public PartyInfo GetCurrentPartyInfo()
	{
		GachaScheme currentScheme = GetCurrentScheme(true);
		if (currentScheme != null && currentScheme.party != null)
		{
			if (!parties.ContainsKey(currentScheme.party))
			{
				return null;
			}
			PartyInfo partyInfo = parties[currentScheme.party];
			partyInfo.end = currentScheme.end;
			return partyInfo;
		}
		return null;
	}
}
