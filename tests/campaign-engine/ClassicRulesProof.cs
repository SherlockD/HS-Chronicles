using System.Text;
using System.Text.Json.Nodes;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class ClassicRulesProof
{
    private const string Package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"HERO_01","tags":[[202,3],[199,10]],"heroPower":"CS2_102","effect":"none"},
          {"id":"HERO_02","tags":[[202,3],[199,8]],"heroPower":"CS2_049","effect":"none"},
          {"id":"HERO_03","tags":[[202,3],[199,7]],"heroPower":"CS2_083b","effect":"none"},
          {"id":"HERO_04","tags":[[202,3],[199,5]],"heroPower":"CS2_101","effect":"none"},
          {"id":"HERO_05","tags":[[202,3],[199,3]],"heroPower":"DS1h_292","effect":"none"},
          {"id":"HERO_06","tags":[[202,3],[199,2]],"heroPower":"CS2_017","effect":"none"},
          {"id":"HERO_07","tags":[[202,3],[199,9]],"heroPower":"CS2_056","effect":"none"},
          {"id":"HERO_08","tags":[[202,3],[199,4]],"heroPower":"CS2_034","effect":"none"},
          {"id":"HERO_09","tags":[[202,3],[199,6]],"heroPower":"CS1h_001","effect":"none"},
          {"id":"CS2_102","tags":[[202,10],[199,10],[2,2]],"effect":"gain-armor"},
          {"id":"CS2_049","tags":[[202,10],[199,8]],"effect":"summon-missing-entourage","reqs":[[12,1],[44,0]],"entourage":["CS2_050","CS2_051","CS2_052","NEW1_009"]},
          {"id":"CS2_083b","tags":[[202,10],[199,7]],"effect":"equip-weapon","entourage":["CS2_082"]},
          {"id":"CS2_101","tags":[[202,10],[199,5]],"effect":"summon","reqs":[[12,1]],"entourage":["CS2_101t"]},
          {"id":"DS1h_292","tags":[[202,10],[199,3],[2,2]],"effect":"damage-enemy-hero"},
          {"id":"CS2_017","tags":[[202,10],[199,2],[2,1]],"effect":"armor-and-hero-enchantment","entourage":["CS2_017o"]},
          {"id":"CS2_056","tags":[[202,10],[199,9],[2,2]],"effect":"damage-hero-draw"},
          {"id":"CS2_034","tags":[[202,10],[199,4],[2,1]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"CS1h_001","tags":[[202,10],[199,6],[2,2]],"effect":"heal-target","reqs":[[11,0]]},
          {"id":"CS2_050","tags":[[202,4],[199,8],[200,21]],"effect":"none"},
          {"id":"CS2_051","tags":[[202,4],[199,8],[200,21],[190,1]],"effect":"none"},
          {"id":"CS2_052","tags":[[202,4],[199,8],[200,21],[192,1]],"effect":"none"},
          {"id":"NEW1_009","tags":[[202,4],[199,8],[200,21],[2,1]],"effect":"end-turn-heal-friendly-minions"},
          {"id":"CS2_082","tags":[[202,7],[199,7]],"effect":"none"},
          {"id":"CS2_101t","tags":[[202,4],[199,5]],"effect":"none"},
          {"id":"CS2_017o","tags":[[202,6],[199,2],[338,1],[2,1]],"effect":"stat-enchantment"},
          {"id":"CS2_023","tags":[[202,5],[199,4],[2,2]],"effect":"draw"},
          {"id":"CS2_077","tags":[[202,5],[199,7],[2,4]],"effect":"draw"},
          {"id":"CS2_075","tags":[[202,5],[199,7],[2,3]],"effect":"damage-enemy-hero"},
          {"id":"CS1_130","tags":[[202,5],[199,6],[2,2]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"CS2_004","tags":[[202,5],[199,6],[2,1]],"effect":"apply-target-enchantment-and-draw","reqs":[[1,0],[11,0]],"entourage":["CS2_004e"]},
          {"id":"CS2_004e","tags":[[202,6],[199,6],[3,2]],"effect":"stat-enchantment"},
          {"id":"CS2_087","tags":[[202,5],[199,5]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["CS2_087e"]},
          {"id":"CS2_087e","tags":[[202,6],[199,5],[2,3]],"effect":"stat-enchantment"},
          {"id":"CS2_122","tags":[[202,4],[199,12],[362,1]],"effect":"other-friendly-minions-aura","entourage":["CS2_122e"]},
          {"id":"CS2_122e","tags":[[202,6],[199,12],[2,1]],"effect":"stat-enchantment"},
          {"id":"CS2_222","tags":[[202,4],[199,12],[362,1]],"effect":"other-friendly-minions-aura","entourage":["CS2_222o"]},
          {"id":"CS2_222o","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_029","tags":[[202,4],[199,12],[217,1],[2,2]],"effect":"deathrattle-damage-enemy-hero"},
          {"id":"EX1_096","tags":[[202,4],[199,12],[217,1],[2,1]],"effect":"deathrattle-draw"},
          {"id":"EX1_556","tags":[[202,4],[199,12],[217,1]],"effect":"deathrattle-summon","entourage":["skele21"]},
          {"id":"skele21","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"EX1_110","tags":[[202,4],[199,12],[217,1]],"effect":"deathrattle-summon","entourage":["EX1_110t"]},
          {"id":"EX1_110t","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"EX1_289","tags":[[202,5],[199,4],[219,1],[2,8]],"effect":"secret-armor-when-hero-attacked"},
          {"id":"EX1_287","tags":[[202,5],[199,4],[219,1]],"effect":"secret-counter-spell"},
          {"id":"CS2_024","tags":[[202,5],[199,4],[208,1],[2,3]],"effect":"spell-damage-and-freeze","reqs":[[11,0]]},
          {"id":"CS2_031","tags":[[202,5],[199,4],[208,1],[2,4]],"effect":"freeze-or-damage-target","reqs":[[11,0]]},
          {"id":"CS2_026","tags":[[202,5],[199,4],[208,1]],"effect":"freeze-enemy-minions"},
          {"id":"CS2_028","tags":[[202,5],[199,4],[208,1],[2,2]],"effect":"spell-damage-and-freeze"},
          {"id":"EX1_275","tags":[[202,5],[199,4],[208,1],[2,1]],"effect":"freeze-damage-adjacent-minions","reqs":[[1,0],[11,0]]},
          {"id":"CS2_234","tags":[[202,5],[199,6]],"effect":"destroy-target-minion","reqs":[[1,0],[8,3],[11,0]]},
          {"id":"EX1_622","tags":[[202,5],[199,6]],"effect":"destroy-target-minion","reqs":[[1,0],[11,0],[41,5]]},
          {"id":"CS1_112","tags":[[202,5],[199,6],[2,2],[3,2]],"effect":"spell-damage-enemies-heal-friends"},
          {"id":"CS2_037","tags":[[202,5],[199,8],[208,1],[2,1]],"effect":"spell-damage-and-freeze","reqs":[[3,0],[11,0]]},
          {"id":"CS2_062","tags":[[202,5],[199,9],[2,3]],"effect":"spell-damage-all"},
          {"id":"EX1_400","tags":[[202,5],[199,10],[2,1]],"effect":"spell-damage-all-minions"},
          {"id":"CS2_093","tags":[[202,5],[199,5],[2,2]],"effect":"spell-damage-enemies"},
          {"id":"CS2_025","tags":[[202,5],[199,4],[2,1]],"effect":"spell-damage-enemy-minions"},
          {"id":"EX1_278","tags":[[202,5],[199,7],[2,1],[3,1]],"effect":"spell-damage-target-and-draw","reqs":[[11,0]]},
          {"id":"CS2_094","tags":[[202,5],[199,5],[2,3],[3,1]],"effect":"spell-damage-target-and-draw","reqs":[[11,0]]},
          {"id":"EX1_173","tags":[[202,5],[199,2],[2,5],[3,1]],"effect":"spell-damage-target-and-draw","reqs":[[11,0]]},
          {"id":"CS2_061","tags":[[202,5],[199,9],[2,2],[3,2]],"effect":"spell-damage-target-heal-hero","reqs":[[11,0]]},
          {"id":"EX1_624","tags":[[202,5],[199,6],[2,5],[3,5]],"effect":"spell-damage-target-heal-hero","reqs":[[11,0]]},
          {"id":"EX1_354","tags":[[202,5],[199,5],[2,8],[3,3]],"effect":"heal-target-and-draw","reqs":[[11,0]]},
          {"id":"EX1_161","tags":[[202,5],[199,2],[2,2]],"effect":"destroy-minion-draw-opponent","reqs":[[1,0],[11,0]]},
          {"id":"EX1_309","tags":[[202,5],[199,9],[2,3]],"effect":"destroy-target-heal-hero","reqs":[[1,0],[11,0]]},
          {"id":"CS2_076","tags":[[202,5],[199,7]],"effect":"destroy-target-minion","reqs":[[1,0],[3,0],[11,0]]},
          {"id":"EX1_332","tags":[[202,5],[199,6]],"effect":"silence-target","reqs":[[1,0],[11,0]]},
          {"id":"EX1_048","tags":[[202,4],[199,12],[218,1]],"effect":"silence-target","reqs":[[1,0],[9,0],[22,0]]},
          {"id":"CS2_203","tags":[[202,4],[199,12],[218,1],[200,20]],"effect":"silence-target","reqs":[[1,0],[22,0]]},
          {"id":"EX1_581","tags":[[202,5],[199,7]],"effect":"return-target-to-hand","reqs":[[1,0],[3,0],[11,0]]},
          {"id":"EX1_049","tags":[[202,4],[199,12],[218,1]],"effect":"return-target-to-hand","reqs":[[1,0],[2,0],[9,0],[22,0]]},
          {"id":"EX1_057","tags":[[202,4],[199,12],[218,1]],"effect":"return-target-to-hand","reqs":[[1,0],[2,0],[9,0],[22,0]]},
          {"id":"CS2_088","tags":[[202,4],[199,5],[218,1],[2,6]],"effect":"heal-hero"},
          {"id":"EX1_583","tags":[[202,4],[199,12],[218,1],[2,4]],"effect":"heal-hero"},
          {"id":"DS1_055","tags":[[202,4],[199,12],[218,1],[2,2]],"effect":"heal-friendly-characters"},
          {"id":"EX1_621","tags":[[202,5],[199,6],[2,4]],"effect":"heal-all-minions"},
          {"id":"CS2_117","tags":[[202,4],[199,12],[218,1],[2,3]],"effect":"heal-target","reqs":[[22,0]]},
          {"id":"EX1_011","tags":[[202,4],[199,12],[218,1],[2,2]],"effect":"heal-target","reqs":[[22,0]]},
          {"id":"CS2_089","tags":[[202,5],[199,5],[2,6]],"effect":"heal-target","reqs":[[11,0]]},
          {"id":"CS2_007","tags":[[202,5],[199,2],[2,8]],"effect":"heal-target","reqs":[[11,0]]},
          {"id":"CS2_072","tags":[[202,5],[199,7],[2,2]],"effect":"spell-damage-target","reqs":[[1,0],[11,0],[47,0]]},
          {"id":"CS2_057","tags":[[202,5],[199,9],[2,4]],"effect":"spell-damage-target","reqs":[[1,0],[11,0]]},
          {"id":"DS1_185","tags":[[202,5],[199,3],[2,2]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"CS2_008","tags":[[202,5],[199,2],[2,1]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"EX1_279","tags":[[202,5],[199,4],[2,10]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"DS1_233","tags":[[202,5],[199,3],[2,5]],"effect":"damage-enemy-hero"},
          {"id":"CS2_189","tags":[[202,4],[199,12],[218,1],[2,1]],"effect":"damage-target","reqs":[[9,0],[22,0]]},
          {"id":"CS2_141","tags":[[202,4],[199,12],[218,1],[2,1]],"effect":"damage-target","reqs":[[9,0],[22,0]]},
          {"id":"CS2_150","tags":[[202,4],[199,12],[218,1],[2,2]],"effect":"damage-target","reqs":[[9,0],[22,0]]},
          {"id":"CS2_042","tags":[[202,4],[199,8],[218,1],[2,3]],"effect":"damage-target","reqs":[[22,0]]},
          {"id":"EX1_302","tags":[[202,5],[199,9],[2,1],[3,1]],"effect":"spell-damage-target-draw-if-dead","reqs":[[1,0],[11,0]]},
          {"id":"EX1_391","tags":[[202,5],[199,10],[2,2],[3,1]],"effect":"spell-damage-target-draw-if-alive","reqs":[[1,0],[11,0]]},
          {"id":"EX1_277","tags":[[202,5],[199,4],[349,1],[2,3]],"effect":"split-spell-damage"},
          {"id":"EX1_384","tags":[[202,5],[199,5],[349,1],[2,8]],"effect":"split-spell-damage"},
          {"id":"EX1_082","tags":[[202,4],[199,12],[218,1],[2,3]],"effect":"split-battlecry-damage"},
          {"id":"EX1_124","tags":[[202,5],[199,7],[220,1],[2,2],[3,4]],"effect":"combo-spell-damage-target","reqs":[[11,0]]},
          {"id":"CS2_073","tags":[[202,5],[199,7],[220,1]],"effect":"combo-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["CS2_073e","CS2_073e2"]},
          {"id":"CS2_073e","tags":[[202,6],[199,7],[2,2]],"effect":"stat-enchantment"},
          {"id":"CS2_073e2","tags":[[202,6],[199,7],[2,4]],"effect":"stat-enchantment"},
          {"id":"CS2_092","tags":[[202,5],[199,5]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["CS2_092e"]},
          {"id":"CS2_092e","tags":[[202,6],[199,5],[2,4],[3,4]],"effect":"stat-enchantment"},
          {"id":"CS2_009","tags":[[202,5],[199,2]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["CS2_009e"]},
          {"id":"CS2_009e","tags":[[202,6],[199,2],[2,2],[3,2],[190,1]],"effect":"stat-enchantment"},
          {"id":"CS2_045","tags":[[202,5],[199,8]],"effect":"apply-target-enchantment","reqs":[[2,0],[11,0]],"entourage":["CS2_045e"]},
          {"id":"CS2_045e","tags":[[202,6],[199,8],[2,3],[338,1]],"effect":"stat-enchantment"},
          {"id":"CS2_188","tags":[[202,4],[199,12],[218,1]],"effect":"apply-target-enchantment","reqs":[[1,0],[22,0]],"entourage":["CS2_188o"]},
          {"id":"CS2_188o","tags":[[202,6],[199,12],[2,2],[338,1]],"effect":"stat-enchantment"},
          {"id":"EX1_046","tags":[[202,4],[199,12],[218,1]],"effect":"apply-target-enchantment","reqs":[[1,0],[22,0]],"entourage":["EX1_046e"]},
          {"id":"EX1_046e","tags":[[202,6],[199,12],[2,2],[338,1]],"effect":"stat-enchantment"},
          {"id":"EX1_019","tags":[[202,4],[199,12],[218,1]],"effect":"apply-target-enchantment","reqs":[[1,0],[2,0],[22,0]],"entourage":["EX1_019e"]},
          {"id":"EX1_019e","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_623","tags":[[202,4],[199,6],[218,1]],"effect":"apply-target-enchantment","reqs":[[1,0],[2,0],[22,0]],"entourage":["EX1_623e"]},
          {"id":"EX1_623e","tags":[[202,6],[199,6],[3,3]],"effect":"stat-enchantment"},
          {"id":"CS2_011","tags":[[202,5],[199,2]],"effect":"apply-friends-enchantment","entourage":["CS2_011o"]},
          {"id":"CS2_011o","tags":[[202,6],[199,2],[2,2],[338,1]],"effect":"stat-enchantment"},
          {"id":"CS2_046","tags":[[202,5],[199,8]],"effect":"apply-friendly-minions-enchantment","entourage":["CS2_046e"]},
          {"id":"CS2_046e","tags":[[202,6],[199,8],[2,3],[338,1]],"effect":"stat-enchantment"},
          {"id":"CS2_005","tags":[[202,5],[199,2],[2,2]],"effect":"armor-and-hero-enchantment","entourage":["CS2_005o"]},
          {"id":"CS2_005o","tags":[[202,6],[199,2],[2,2],[338,1]],"effect":"stat-enchantment"},
          {"id":"EX1_570","tags":[[202,5],[199,2],[2,4]],"effect":"hero-enchantment-and-armor","entourage":["EX1_570e"]},
          {"id":"EX1_570e","tags":[[202,6],[199,2],[2,4],[338,1]],"effect":"stat-enchantment"},
          {"id":"CS2_105","tags":[[202,5],[199,10]],"effect":"apply-hero-enchantment","entourage":["CS2_105e"]},
          {"id":"CS2_105e","tags":[[202,6],[199,10],[2,4],[338,1]],"effect":"stat-enchantment"},
          {"id":"EX1_050","tags":[[202,4],[199,12],[218,1],[2,2]],"effect":"draw-both"},
          {"id":"EX1_392","tags":[[202,5],[199,10]],"effect":"draw-for-damaged-friends","reqs":[[1,0]]},
          {"id":"EX1_371","tags":[[202,5],[199,5]],"effect":"grant-divine-shield-target","reqs":[[1,0],[11,0]]},
          {"id":"EX1_362","tags":[[202,4],[199,5],[218,1]],"effect":"grant-divine-shield-target","reqs":[[1,0],[2,0],[9,0],[22,0]]},
          {"id":"CS2_039","tags":[[202,5],[199,8]],"effect":"grant-windfury-target","reqs":[[1,0],[11,0]]},
          {"id":"EX1_587","tags":[[202,4],[199,8],[218,1]],"effect":"grant-windfury-target","reqs":[[1,0],[2,0],[22,0]]},
          {"id":"CS2_147","tags":[[202,4],[199,12],[218,1],[2,1]],"effect":"draw"},
          {"id":"EX1_015","tags":[[202,4],[199,12],[218,1],[2,1]],"effect":"draw"},
          {"id":"EX1_284","tags":[[202,4],[199,12],[218,1],[2,1],[192,1],[200,24]],"effect":"draw"},
          {"id":"EX1_606","tags":[[202,5],[199,10],[2,5],[3,1]],"effect":"armor-and-draw"},
          {"id":"EX1_154","tags":[[202,5],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_154a","EX1_154b"]},
          {"id":"EX1_155","tags":[[202,5],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_155a","EX1_155b"]},
          {"id":"EX1_160","tags":[[202,5],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_160a","EX1_160b"]},
          {"id":"EX1_164","tags":[[202,5],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_164a","EX1_164b"]},
          {"id":"EX1_166","tags":[[202,4],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_166a","EX1_166b"]},
          {"id":"EX1_178","tags":[[202,4],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_178a","EX1_178b"]},
          {"id":"EX1_573","tags":[[202,4],[199,2],[443,1]],"effect":"choose-one","entourage":["EX1_573a","EX1_573b"]},
          {"id":"NEW1_007","tags":[[202,5],[199,2],[443,1]],"effect":"choose-one","entourage":["NEW1_007a","NEW1_007b"]},
          {"id":"NEW1_008","tags":[[202,4],[199,2],[443,1]],"effect":"choose-one","entourage":["NEW1_008a","NEW1_008b"]},
          {"id":"EX1_154a","tags":[[202,5],[199,2],[2,3]],"effect":"spell-damage-target","reqs":[[1,0],[11,0]]},
          {"id":"EX1_154b","tags":[[202,5],[199,2],[2,1],[3,1]],"effect":"spell-damage-target-and-draw","reqs":[[1,0],[11,0]]},
          {"id":"EX1_155a","tags":[[202,5],[199,2]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["EX1_155ae"]},
          {"id":"EX1_155b","tags":[[202,5],[199,2]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["EX1_155be"]},
          {"id":"EX1_155ae","tags":[[202,6],[199,2],[2,4],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_155be","tags":[[202,6],[199,2],[2,0],[3,4],[190,1]],"effect":"stat-enchantment"},
          {"id":"EX1_160a","tags":[[202,5],[199,2]],"effect":"summon","entourage":["EX1_160t"]},
          {"id":"EX1_160b","tags":[[202,5],[199,2]],"effect":"apply-friendly-minions-enchantment","entourage":["EX1_160be"]},
          {"id":"EX1_160t","tags":[[202,4],[199,2],[200,20]],"effect":"none"},
          {"id":"EX1_160be","tags":[[202,6],[199,2],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_164a","tags":[[202,5],[199,2],[2,2]],"effect":"gain-full-mana"},
          {"id":"EX1_164b","tags":[[202,5],[199,2],[2,3]],"effect":"draw"},
          {"id":"EX1_166a","tags":[[202,5],[199,2],[2,2]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"EX1_166b","tags":[[202,5],[199,2],[339,1]],"effect":"silence-target","reqs":[[1,0],[11,0]]},
          {"id":"EX1_178a","tags":[[202,5],[199,2]],"effect":"apply-source-enchantment","entourage":["EX1_178ae"]},
          {"id":"EX1_178b","tags":[[202,5],[199,2]],"effect":"apply-source-enchantment","entourage":["EX1_178be"]},
          {"id":"EX1_178ae","tags":[[202,6],[199,2],[2,0],[3,5],[190,1]],"effect":"stat-enchantment"},
          {"id":"EX1_178be","tags":[[202,6],[199,2],[2,5],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_573a","tags":[[202,5],[199,2]],"effect":"apply-other-friendly-minions-enchantment","entourage":["EX1_573ae"]},
          {"id":"EX1_573b","tags":[[202,5],[199,2],[2,2]],"effect":"summon","entourage":["EX1_573t"]},
          {"id":"EX1_573ae","tags":[[202,6],[199,2],[2,2],[3,2]],"effect":"stat-enchantment"},
          {"id":"EX1_573t","tags":[[202,4],[199,2],[190,1]],"effect":"none"},
          {"id":"NEW1_007a","tags":[[202,5],[199,2],[2,2]],"effect":"spell-damage-enemy-minions"},
          {"id":"NEW1_007b","tags":[[202,5],[199,2],[2,5]],"effect":"spell-damage-target","reqs":[[1,0],[11,0]]},
          {"id":"NEW1_008a","tags":[[202,5],[199,2],[2,2]],"effect":"draw"},
          {"id":"NEW1_008b","tags":[[202,5],[199,2],[2,5]],"effect":"heal-target","reqs":[[11,0]]},
          {"id":"CS2_027","tags":[[202,5],[199,4],[2,2]],"effect":"summon","reqs":[[12,1]],"entourage":["CS2_mirror"]},
          {"id":"CS2_mirror","tags":[[202,4],[199,4],[190,1]],"effect":"none"},
          {"id":"CS2_151","tags":[[202,4],[199,12],[218,1]],"effect":"summon-right","entourage":["CS2_152"]},
          {"id":"CS2_196","tags":[[202,4],[199,12],[218,1]],"effect":"summon-right","entourage":["CS2_boar"]},
          {"id":"EX1_025","tags":[[202,4],[199,12],[218,1]],"effect":"summon-right","entourage":["EX1_025t"]},
          {"id":"EX1_506","tags":[[202,4],[199,12],[218,1],[200,14]],"effect":"summon-right","entourage":["EX1_506a"]},
          {"id":"CS2_152","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"CS2_boar","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"EX1_025t","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"EX1_506a","tags":[[202,4],[199,12],[200,14]],"effect":"none"},
          {"id":"EX1_116","tags":[[202,4],[199,12],[218,1],[197,1],[2,2]],"effect":"summon-opponent","entourage":["EX1_116t"]},
          {"id":"EX1_562","tags":[[202,4],[199,12],[218,1],[200,24]],"effect":"summon-alternating-until-full","entourage":["EX1_116t"]},
          {"id":"EX1_116t","tags":[[202,4],[199,12],[200,24]],"effect":"none"},
          {"id":"EX1_248","tags":[[202,5],[199,8],[2,2],[215,2]],"effect":"summon","reqs":[[12,1]],"entourage":["EX1_tk11"]},
          {"id":"EX1_tk11","tags":[[202,4],[199,8],[190,1]],"effect":"none"},
          {"id":"NEW1_031","tags":[[202,5],[199,3]],"effect":"summon-random-entourage","reqs":[[12,1]],"entourage":["NEW1_032","NEW1_033","NEW1_034"]},
          {"id":"NEW1_032","tags":[[202,4],[199,3],[200,20],[190,1]],"effect":"none"},
          {"id":"NEW1_033","tags":[[202,4],[199,3],[200,20],[362,1]],"effect":"other-friendly-minions-aura","entourage":["NEW1_033o"]},
          {"id":"NEW1_034","tags":[[202,4],[199,3],[200,20],[197,1]],"effect":"none"},
          {"id":"NEW1_033o","tags":[[202,6],[199,3],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_398","tags":[[202,4],[199,10],[218,1]],"effect":"equip-weapon","entourage":["EX1_398t"]},
          {"id":"EX1_398t","tags":[[202,7],[199,10]],"effect":"none"},
          {"id":"CS2_059","tags":[[202,4],[199,9],[191,1],[200,15]],"effect":"trigger:turn-end:buff-random-other-ally","entourage":["CS2_059o"]},
          {"id":"CS2_059o","tags":[[202,6],[199,9],[2,0],[3,1]],"effect":"stat-enchantment"},
          {"id":"CS2_235","tags":[[202,4],[199,6],[2,1]],"effect":"trigger:minion-healed:draw"},
          {"id":"CS2_237","tags":[[202,4],[199,3],[2,1],[3,20],[200,20]],"effect":"trigger:friendly-race-summoned:draw"},
          {"id":"EX1_001","tags":[[202,4],[199,12]],"effect":"trigger:character-healed:buff-source","entourage":["EX1_001e"]},
          {"id":"EX1_001e","tags":[[202,6],[199,12],[2,2],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_004","tags":[[202,4],[199,12]],"effect":"trigger:turn-end:buff-random-other-ally","entourage":["EX1_004e"]},
          {"id":"EX1_004e","tags":[[202,6],[199,12],[2,0],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_007","tags":[[202,4],[199,12],[2,1]],"effect":"trigger:self-damaged:draw"},
          {"id":"EX1_044","tags":[[202,4],[199,12]],"effect":"trigger:own-card:buff-source","entourage":["EX1_044e"]},
          {"id":"EX1_044e","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_055","tags":[[202,4],[199,12]],"effect":"trigger:own-spell:buff-source","entourage":["EX1_055o"]},
          {"id":"EX1_055o","tags":[[202,6],[199,12],[2,2],[3,0],[338,1]],"effect":"stat-enchantment"},
          {"id":"EX1_080","tags":[[202,4],[199,12]],"effect":"trigger:any-secret:buff-source","entourage":["EX1_080o"]},
          {"id":"EX1_080o","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_095","tags":[[202,4],[199,12],[2,1]],"effect":"trigger:own-spell:draw"},
          {"id":"EX1_102","tags":[[202,4],[199,12],[2,2]],"effect":"trigger:turn-start:damage-random-enemy"},
          {"id":"EX1_249","tags":[[202,4],[199,12],[2,2]],"effect":"trigger:turn-end:damage-other-characters"},
          {"id":"EX1_258","tags":[[202,4],[199,8]],"effect":"trigger:own-overload:buff-source","entourage":["EX1_258e"]},
          {"id":"EX1_258e","tags":[[202,6],[199,8],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_274","tags":[[202,4],[199,4]],"effect":"trigger:turn-end-with-secret:buff-source","entourage":["EX1_274e"]},
          {"id":"EX1_274e","tags":[[202,6],[199,4],[2,2],[3,2]],"effect":"stat-enchantment"},
          {"id":"EX1_298","tags":[[202,4],[199,12],[2,8],[227,1]],"effect":"trigger:turn-end:damage-random-enemy"},
          {"id":"EX1_399","tags":[[202,4],[199,12]],"effect":"trigger:self-damaged:buff-source","entourage":["EX1_399e"]},
          {"id":"EX1_399e","tags":[[202,6],[199,12],[2,3],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_402","tags":[[202,4],[199,10],[2,1]],"effect":"trigger:friendly-minion-damaged:armor"},
          {"id":"EX1_509","tags":[[202,4],[199,12],[200,14],[3,14]],"effect":"trigger:race-summoned:buff-source","entourage":["EX1_509e"]},
          {"id":"EX1_509e","tags":[[202,6],[199,12],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_531","tags":[[202,4],[199,3],[200,20],[3,20]],"effect":"trigger:friendly-race-died:buff-source","entourage":["EX1_531e"]},
          {"id":"EX1_531e","tags":[[202,6],[199,3],[2,2],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_559","tags":[[202,4],[199,4]],"effect":"trigger:own-spell:add-to-hand","entourage":["CS2_029"]},
          {"id":"CS2_029","tags":[[202,5],[199,4],[2,6]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"EX1_575","tags":[[202,4],[199,8],[2,1],[200,21]],"effect":"trigger:turn-end:draw"},
          {"id":"EX1_595","tags":[[202,4],[199,12],[2,1]],"effect":"trigger:friendly-minion-died:draw"},
          {"id":"EX1_597","tags":[[202,4],[199,12],[2,1]],"effect":"trigger:turn-end:damage-self-and-summon","entourage":["EX1_598"]},
          {"id":"EX1_598","tags":[[202,4],[199,12],[200,15]],"effect":"none"},
          {"id":"EX1_604","tags":[[202,4],[199,10]],"effect":"trigger:minion-damaged:buff-source","entourage":["EX1_604o"]},
          {"id":"EX1_604o","tags":[[202,6],[199,10],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_614","tags":[[202,4],[199,12],[200,15]],"effect":"trigger:own-card:summon-right","entourage":["EX1_614t"]},
          {"id":"EX1_614t","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"NEW1_012","tags":[[202,4],[199,4]],"effect":"trigger:own-spell:buff-source","entourage":["NEW1_012o"]},
          {"id":"NEW1_012o","tags":[[202,6],[199,4],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"NEW1_021","tags":[[202,4],[199,12]],"effect":"trigger:turn-start:destroy-minions"},
          {"id":"NEW1_026","tags":[[202,4],[199,12]],"effect":"trigger:own-spell:summon-right","entourage":["NEW1_026t"]},
          {"id":"NEW1_026t","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"NEW1_037","tags":[[202,4],[199,12]],"effect":"trigger:turn-end:buff-random-other-ally","entourage":["NEW1_037e"]},
          {"id":"NEW1_037e","tags":[[202,6],[199,12],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"NEW1_038","tags":[[202,4],[199,12]],"effect":"trigger:each-turn-end:buff-source","entourage":["NEW1_038o"]},
          {"id":"NEW1_038o","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"NEW1_040","tags":[[202,4],[199,12]],"effect":"trigger:turn-end:summon-right","entourage":["NEW1_040t"]},
          {"id":"NEW1_040t","tags":[[202,4],[199,12],[190,1]],"effect":"none"},
          {"id":"tt_004","tags":[[202,4],[199,12]],"effect":"trigger:minion-died:buff-source","entourage":["tt_004o"]},
          {"id":"tt_004o","tags":[[202,6],[199,12],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"DS1_175","tags":[[202,4],[199,3],[362,1],[3,20],[200,20]],"effect":"other-friendly-race-aura","entourage":["DS1_175o"]},
          {"id":"DS1_175o","tags":[[202,6],[199,3],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"NEW1_027","tags":[[202,4],[199,12],[362,1],[3,23],[200,23]],"effect":"other-friendly-race-aura","entourage":["NEW1_027e"]},
          {"id":"NEW1_027e","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_507","tags":[[202,4],[199,12],[362,1],[3,14],[200,14]],"effect":"other-race-aura","entourage":["EX1_507e"]},
          {"id":"EX1_507e","tags":[[202,6],[199,12],[2,2],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_508","tags":[[202,4],[199,12],[362,1],[3,14],[200,14]],"effect":"other-race-aura","entourage":["EX1_508o"]},
          {"id":"EX1_508o","tags":[[202,6],[199,12],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_162","tags":[[202,4],[199,12],[362,1],[200,20]],"effect":"adjacent-minions-aura","entourage":["EX1_162o"]},
          {"id":"EX1_162o","tags":[[202,6],[199,12],[2,1],[3,0]],"effect":"stat-enchantment"},
          {"id":"EX1_565","tags":[[202,4],[199,8],[362,1],[200,21]],"effect":"adjacent-minions-aura","entourage":["EX1_565o"]},
          {"id":"EX1_565o","tags":[[202,6],[199,8],[2,2],[3,0]],"effect":"stat-enchantment"},
          {"id":"DS1_178","tags":[[202,4],[199,3],[362,1],[3,20],[200,20]],"effect":"friendly-race-aura","entourage":["DS1_178e"]},
          {"id":"DS1_178e","tags":[[202,6],[199,3]],"effect":"grant-charge"},
          {"id":"EX1_608","tags":[[202,4],[199,4],[362,1],[2,1]],"effect":"friendly-spell-discount-aura"},
          {"id":"CS2_227","tags":[[202,4],[199,12],[362,1],[2,3]],"effect":"friendly-minion-surcharge-aura"},
          {"id":"EX1_616","tags":[[202,4],[199,12],[362,1],[2,1]],"effect":"minion-surcharge-aura"},
          {"id":"CS2_146","tags":[[202,4],[199,12],[362,1],[200,23]],"effect":"charge-with-weapon-aura"},
          {"id":"EX1_012","tags":[[202,4],[199,12],[217,1],[192,1],[2,1]],"effect":"deathrattle-draw"},
          {"id":"EX1_016","tags":[[202,4],[199,12],[217,1]],"effect":"deathrattle-control-random-enemy-minion"},
          {"id":"EX1_097","tags":[[202,4],[199,12],[217,1],[190,1],[2,2]],"effect":"deathrattle-damage-all"},
          {"id":"EX1_383","tags":[[202,4],[199,5],[217,1],[190,1],[194,1]],"effect":"deathrattle-equip-weapon","entourage":["EX1_383t"]},
          {"id":"EX1_383t","tags":[[202,7],[199,5]],"effect":"none"},
          {"id":"EX1_534","tags":[[202,4],[199,3],[217,1],[200,20],[2,2]],"effect":"deathrattle-summon","entourage":["EX1_534t"]},
          {"id":"EX1_534t","tags":[[202,4],[199,3],[200,20]],"effect":"none"},
          {"id":"EX1_577","tags":[[202,4],[199,12],[217,1],[200,20]],"effect":"deathrattle-summon-opponent","entourage":["EX1_finkle"]},
          {"id":"EX1_finkle","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"CS2_108","tags":[[202,5],[199,10]],"effect":"destroy-target-minion","reqs":[[1,0],[3,0],[4,0],[11,0]]},
          {"id":"EX1_002","tags":[[202,4],[199,12],[218,1]],"effect":"destroy-target-minion","reqs":[[1,0],[3,0],[22,0],[46,0]]},
          {"id":"EX1_005","tags":[[202,4],[199,12],[218,1]],"effect":"destroy-target-minion","reqs":[[1,0],[22,0],[41,7]]},
          {"id":"EX1_066","tags":[[202,4],[199,12],[218,1]],"effect":"destroy-enemy-weapon"},
          {"id":"EX1_312","tags":[[202,5],[199,9]],"effect":"destroy-all-minions"},
          {"id":"EX1_283","tags":[[202,4],[199,12],[218,1],[208,1]],"effect":"freeze-target","reqs":[[22,0]]},
          {"id":"EX1_313","tags":[[202,4],[199,9],[218,1],[200,15],[2,5]],"effect":"battlecry-damage-own-hero"},
          {"id":"EX1_319","tags":[[202,4],[199,9],[218,1],[200,15],[2,3]],"effect":"battlecry-damage-own-hero"},
          {"id":"CS2_181","tags":[[202,4],[199,12],[218,1],[2,4]],"effect":"battlecry-damage-source"},
          {"id":"CS2_064","tags":[[202,4],[199,9],[218,1],[200,15],[2,1]],"effect":"battlecry-damage-other-characters"},
          {"id":"EX1_238","tags":[[202,5],[199,8],[215,1],[2,3]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"EX1_241","tags":[[202,5],[199,8],[215,2],[2,5]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"EX1_544","tags":[[202,5],[199,3],[2,1]],"effect":"reveal-minions-destroy-enemy-secrets-and-draw"},
          {"id":"EX1_591","tags":[[202,4],[199,6],[362,1]],"effect":"healing-is-damage-aura"},
          {"id":"EX1_130","tags":[[202,5],[199,5],[219,1]],"effect":"secret-summon-defender","entourage":["EX1_130a"]},
          {"id":"EX1_132","tags":[[202,5],[199,5],[219,1]],"effect":"secret-reflect-hero-damage"},
          {"id":"EX1_136","tags":[[202,5],[199,5],[219,1]],"effect":"secret-revive-minion"},
          {"id":"EX1_294","tags":[[202,5],[199,4],[219,1]],"effect":"secret-copy-played-minion"},
          {"id":"EX1_295","tags":[[202,5],[199,4],[219,1]],"effect":"secret-prevent-fatal-damage","entourage":["EX1_295o"]},
          {"id":"EX1_379","tags":[[202,5],[199,5],[219,1]],"effect":"secret-enchant-played-minion","entourage":["EX1_379e"]},
          {"id":"EX1_533","tags":[[202,5],[199,3],[219,1]],"effect":"secret-redirect-hero-attack"},
          {"id":"EX1_554","tags":[[202,5],[199,3],[219,1],[2,3]],"effect":"secret-summon-when-minion-attacked","entourage":["EX1_554t"]},
          {"id":"EX1_594","tags":[[202,5],[199,4],[219,1]],"effect":"secret-destroy-minion-attacking-hero"},
          {"id":"EX1_609","tags":[[202,5],[199,3],[219,1],[2,4]],"effect":"secret-damage-played-minion"},
          {"id":"EX1_610","tags":[[202,5],[199,3],[219,1],[2,2]],"effect":"secret-damage-enemies-when-hero-attacked"},
          {"id":"EX1_611","tags":[[202,5],[199,3],[219,1],[2,2]],"effect":"secret-return-minion-attacker"},
          {"id":"tt_010","tags":[[202,5],[199,4],[219,1]],"effect":"secret-intercept-targeted-spell","entourage":["tt_010a"]},
          {"id":"EX1_130a","tags":[[202,4],[199,5]],"effect":"none"},
          {"id":"EX1_295o","tags":[[202,6],[199,4],[338,1]],"effect":"immune-this-turn"},
          {"id":"EX1_379e","tags":[[202,6],[199,5],[2,1]],"effect":"set-max-health"},
          {"id":"EX1_554t","tags":[[202,4],[199,3],[200,20]],"effect":"none"},
          {"id":"tt_010a","tags":[[202,4],[199,4]],"effect":"none"},
          {"id":"CS2_041","tags":[[202,5],[199,8]],"effect":"heal-full-and-enchant-minion","reqs":[[1,0],[11,0]],"entourage":["CS2_041e"]},
          {"id":"CS2_041e","tags":[[202,6],[199,8],[2,0],[3,0],[190,1]],"effect":"stat-enchantment"},
          {"id":"CS2_074","tags":[[202,5],[199,7]],"effect":"apply-weapon-enchantment","reqs":[[13,0]],"entourage":["CS2_074e"]},
          {"id":"CS2_074e","tags":[[202,6],[199,7],[2,2],[3,0]],"effect":"stat-enchantment"},
          {"id":"CS2_103","tags":[[202,5],[199,10]],"effect":"apply-target-enchantment","reqs":[[1,0],[2,0],[11,0]],"entourage":["CS2_103e2"]},
          {"id":"CS2_103e2","tags":[[202,6],[199,10],[2,2],[3,0],[197,1]],"effect":"stat-enchantment"},
          {"id":"DS1_070","tags":[[202,4],[199,3],[218,1]],"effect":"apply-target-enchantment","reqs":[[1,0],[2,0],[10,20],[22,0]],"entourage":["DS1_070o"]},
          {"id":"DS1_070o","tags":[[202,6],[199,3],[2,2],[3,2],[190,1]],"effect":"stat-enchantment"},
          {"id":"EX1_014","tags":[[202,4],[199,12],[218,1],[200,20],[2,2]],"effect":"give-opponent-card","entourage":["EX1_014t"]},
          {"id":"EX1_014t","tags":[[202,5],[199,12]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["EX1_014te"]},
          {"id":"EX1_014te","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_058","tags":[[202,4],[199,12],[218,1]],"effect":"grant-adjacent-taunt"},
          {"id":"EX1_089","tags":[[202,4],[199,12],[218,1],[197,1],[2,1]],"effect":"give-opponent-empty-mana"},
          {"id":"EX1_093","tags":[[202,4],[199,12],[218,1]],"effect":"apply-adjacent-enchantment","entourage":["EX1_093e"]},
          {"id":"EX1_093e","tags":[[202,6],[199,12],[2,1],[3,1],[190,1]],"effect":"stat-enchantment"},
          {"id":"EX1_103","tags":[[202,4],[199,12],[218,1],[200,14],[3,14]],"effect":"apply-other-race-enchantment","entourage":["EX1_103e"]},
          {"id":"EX1_103e","tags":[[202,6],[199,12],[2,0],[3,2]],"effect":"stat-enchantment"},
          {"id":"EX1_133","tags":[[202,7],[199,7],[218,1],[220,1],[2,1],[3,2]],"effect":"combo-weapon-damage-target","reqs":[[22,0]]},
          {"id":"EX1_144","tags":[[202,5],[199,7],[2,2]],"effect":"return-target-with-discount","reqs":[[1,0],[2,0],[11,0]]},
          {"id":"EX1_244","tags":[[202,5],[199,8],[3,21]],"effect":"apply-friendly-race-enchantment","entourage":["EX1_244e"]},
          {"id":"EX1_244e","tags":[[202,6],[199,8],[2,0],[3,2]],"effect":"stat-enchantment"},
          {"id":"EX1_245","tags":[[202,5],[199,8],[339,1],[2,1]],"effect":"silence-and-spell-damage-target","reqs":[[1,0],[11,0]]},
          {"id":"EX1_549","tags":[[202,5],[199,3]],"effect":"apply-target-enchantment","reqs":[[10,20],[11,0]],"entourage":["EX1_549o"]},
          {"id":"EX1_549o","tags":[[202,6],[199,3],[2,2],[338,1]],"effect":"immune-this-turn"},
          {"id":"NEW1_004","tags":[[202,5],[199,7]],"effect":"return-all-minions"},
          {"id":"NEW1_005","tags":[[202,4],[199,7],[220,1]],"effect":"combo-return-target","reqs":[[1,0],[24,0]]},
          {"id":"NEW1_024","tags":[[202,4],[199,12],[218,1],[200,23]],"effect":"apply-weapon-enchantment","entourage":["NEW1_024o"]},
          {"id":"NEW1_024o","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"weapon-enchantment"},
          {"id":"CS2_012","tags":[[202,5],[199,2],[2,4],[3,1]],"effect":"spell-damage-enemy-target-and-others","reqs":[[3,0],[11,0]]},
          {"id":"CS2_104","tags":[[202,5],[199,10]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0],[4,0]],"entourage":["CS2_104e"]},
          {"id":"CS2_104e","tags":[[202,6],[199,10],[2,3],[3,3]],"effect":"stat-enchantment"},
          {"id":"CS2_114","tags":[[202,5],[199,10],[2,2],[3,2]],"effect":"spell-damage-random-enemy-minions","reqs":[[23,2]]},
          {"id":"DS1_183","tags":[[202,5],[199,3],[2,3],[3,2]],"effect":"spell-damage-random-enemy-minions","reqs":[[23,2]]},
          {"id":"EX1_251","tags":[[202,5],[199,8],[2,2],[3,2],[215,2]],"effect":"spell-damage-random-enemy-minions","reqs":[[23,2]]},
          {"id":"EX1_259","tags":[[202,5],[199,8],[2,2],[3,3],[215,2]],"effect":"spell-damage-range-enemy-minions"},
          {"id":"EX1_308","tags":[[202,5],[199,9],[2,4],[3,1]],"effect":"spell-damage-target-and-discard","reqs":[[11,0]]},
          {"id":"EX1_408","tags":[[202,5],[199,10],[2,4],[3,6]],"effect":"spell-damage-with-low-health","reqs":[[11,0]]},
          {"id":"EX1_410","tags":[[202,5],[199,10]],"effect":"damage-target-by-hero-armor","reqs":[[1,0],[11,0]]},
          {"id":"EX1_537","tags":[[202,5],[199,3],[2,5],[3,2]],"effect":"spell-damage-target-and-adjacent","reqs":[[1,0],[11,0]]},
          {"id":"EX1_539","tags":[[202,5],[199,3],[2,3],[3,5]],"effect":"spell-damage-with-friendly-beast","reqs":[[11,0]]},
          {"id":"EX1_578","tags":[[202,5],[199,2]],"effect":"damage-target-by-hero-attack","reqs":[[1,0],[11,0]]},
          {"id":"EX1_593","tags":[[202,4],[199,12],[218,1],[2,3]],"effect":"damage-enemy-hero"},
          {"id":"EX1_603","tags":[[202,4],[199,10],[218,1],[2,1]],"effect":"damage-target-and-enchant","reqs":[[1,0],[9,0],[22,0]],"entourage":["EX1_603e"]},
          {"id":"EX1_603e","tags":[[202,6],[199,10],[2,2]],"effect":"stat-enchantment"},
          {"id":"EX1_607","tags":[[202,5],[199,10],[2,1]],"effect":"damage-target-and-enchant","reqs":[[1,0],[11,0]],"entourage":["EX1_607e"]},
          {"id":"EX1_607e","tags":[[202,6],[199,10],[2,2]],"effect":"stat-enchantment"},
          {"id":"CS2_013","tags":[[202,5],[199,2],[2,1]],"effect":"gain-empty-mana-or-create-card","entourage":["CS2_013t"]},
          {"id":"CS2_013t","tags":[[202,5],[199,2],[2,1]],"effect":"draw"},
          {"id":"CS2_080","tags":[[202,7],[199,7]],"effect":"none"},
          {"id":"CS2_091","tags":[[202,7],[199,5]],"effect":"none"},
          {"id":"CS2_106","tags":[[202,7],[199,10]],"effect":"none"},
          {"id":"CS2_112","tags":[[202,7],[199,10]],"effect":"none"},
          {"id":"EX1_045","tags":[[202,4],[199,12],[227,1]],"effect":"none"},
          {"id":"CS2_033","tags":[[202,4],[199,4],[208,1]],"effect":"none"},
          {"id":"EX1_170","tags":[[202,4],[199,12],[363,1],[200,20]],"effect":"none"},
          {"id":"EX1_522","tags":[[202,4],[199,7],[363,1],[191,1]],"effect":"none"},
          {"id":"NEW1_023","tags":[[202,4],[199,12],[311,1],[332,1],[200,24]],"effect":"none"},
          {"id":"EX1_243","tags":[[202,4],[199,8],[189,1],[215,2]],"effect":"none"},
          {"id":"EX1_247","tags":[[202,7],[199,8],[215,1]],"effect":"none"},
          {"id":"EX1_250","tags":[[202,4],[199,8],[190,1],[215,3]],"effect":"none"},
          {"id":"EX1_567","tags":[[202,7],[199,8],[189,1],[215,2]],"effect":"none"},
          {"id":"EX1_306","tags":[[202,4],[199,9],[218,1],[2,1],[200,15]],"effect":"discard-random"},
          {"id":"EX1_310","tags":[[202,4],[199,9],[218,1],[2,2],[200,15],[197,1]],"effect":"discard-random"},
          {"id":"EX1_317","tags":[[202,5],[199,9],[2,2],[3,15]],"effect":"draw-from-deck-by-race-or-create","entourage":["EX1_317t"]},
          {"id":"EX1_317t","tags":[[202,4],[199,9],[200,15]],"effect":"none"},
          {"id":"EX1_301","tags":[[202,4],[199,9],[218,1],[2,1],[200,15],[190,1]],"effect":"destroy-own-mana"},
          {"id":"CS2_084","tags":[[202,5],[199,3]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["CS2_084e"]},
          {"id":"CS2_084e","tags":[[202,6],[199,3],[2,1]],"effect":"set-max-health"},
          {"id":"EX1_360","tags":[[202,5],[199,5]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["EX1_360e"]},
          {"id":"EX1_360e","tags":[[202,6],[199,5],[2,1]],"effect":"set-attack"},
          {"id":"EX1_382","tags":[[202,4],[199,5],[218,1]],"effect":"apply-target-enchantment","reqs":[[1,0],[3,0],[22,0]],"entourage":["EX1_382e"]},
          {"id":"EX1_382e","tags":[[202,6],[199,5],[2,1]],"effect":"set-attack"},
          {"id":"EX1_619","tags":[[202,5],[199,5]],"effect":"apply-all-minions-enchantment","entourage":["EX1_619e"]},
          {"id":"EX1_619e","tags":[[202,6],[199,5],[2,1]],"effect":"set-max-health"},
          {"id":"EX1_409","tags":[[202,5],[199,10]],"effect":"improve-or-equip-weapon","entourage":["EX1_409e","EX1_409t"]},
          {"id":"EX1_409e","tags":[[202,6],[199,10],[2,1],[3,1]],"effect":"weapon-enchantment"},
          {"id":"EX1_409t","tags":[[202,7],[199,10]],"effect":"none"},
          {"id":"NEW1_025","tags":[[202,4],[199,12],[218,1],[2,1],[200,23]],"effect":"damage-enemy-weapon"},
          {"id":"NEW1_030","tags":[[202,4],[199,12],[218,1],[200,24]],"effect":"destroy-other-minions-and-discard-hand"},
          {"id":"EX1_407","tags":[[202,5],[199,10]],"effect":"destroy-all-minions-except-one","reqs":[[45,2]]},
          {"id":"CS2_003","tags":[[202,5],[199,6]],"effect":"copy-random-opponent-hand-card"},
          {"id":"EX1_339","tags":[[202,5],[199,6],[2,2]],"effect":"copy-random-opponent-deck-cards"},
          {"id":"EX1_345","tags":[[202,5],[199,6]],"effect":"summon-copy-from-opponent-deck","reqs":[[12,1]],"entourage":["EX1_345t"]},
          {"id":"EX1_345t","tags":[[202,4],[199,6]],"effect":"none"},
          {"id":"EX1_129","tags":[[202,5],[199,7],[2,1],[3,1]],"effect":"spell-damage-enemy-minions-and-draw"},
          {"id":"EX1_617","tags":[[202,5],[199,3]],"effect":"destroy-random-enemy-minion","reqs":[[23,1]]},
          {"id":"EX1_626","tags":[[202,5],[199,6],[2,1]],"effect":"silence-enemy-minions-and-draw"},
          {"id":"NEW1_041","tags":[[202,4],[199,12],[218,1],[2,2]],"effect":"destroy-random-enemy-minion-max-attack"},
          {"id":"CS2_172","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"CS2_118","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"CS2_182","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"GAME_005","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"}
        ]}
        """;

    internal static void Run()
    {
        int asset = 9800;
        var package = JsonNode.Parse(Package).AsObject();
        var cards = package["cards"].AsArray();
        AddDefinitions(cards, PreviouslyVerifiedDefinitions);
        AddDefinitions(cards, RandomDefinitions);
        AddDefinitions(cards, TriggerDefinitions);
        AddDefinitions(cards, SpellDefinitions);
        AddDefinitions(cards, StatsDefinitions);
        AddDefinitions(cards, PromoDefinitions);
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(package.ToJsonString()));
        var catalog = CampaignCardCatalog.Read("classic-2014", source, (_, _) => ++asset);
        VerifyPowers(catalog);
        VerifyTotems(catalog);
        VerifySpells(catalog);
        VerifyAuras(catalog);
        VerifyDeathrattles(catalog);
        VerifySecrets(catalog);
        VerifyFreeze(catalog);
        VerifyDamageAndRemoval(catalog);
        VerifyCompoundSpells(catalog);
        VerifyControlAndHealing(catalog);
        VerifyTriggeredSpellBranches(catalog);
        VerifyAdditionalBuffsAndDraw(catalog);
        VerifyClassicChoices(catalog);
        VerifyClassicSummons(catalog);
        VerifyClassicTurnTriggers(catalog);
        VerifyClassicPlayTriggers(catalog);
        VerifyClassicBoardTriggers(catalog);
        VerifyClassicAuras(catalog);
        VerifyClassicRemoval(catalog);
        VerifyClassicDeathrattles(catalog);
        VerifyClassicAttackSecrets(catalog);
        VerifyClassicCardSecrets(catalog);
        VerifyClassicEnchantments(catalog);
        VerifyClassicReturnAndCombo(catalog);
        VerifyClassicDamagePatterns(catalog);
        VerifyClassicDamageModifiers(catalog);
        VerifyClassicPassiveCombat(catalog);
        VerifyClassicWeapons(catalog);
        VerifyClassicManaAndHand(catalog);
        VerifyClassicStatSetting(catalog);
        VerifyClassicTemporaryManaAndPack(catalog);
        VerifyRandomEffects(catalog);
        VerifyPromoEffects(catalog);
        VerifyTriggerEffects(catalog);
        VerifySpellEffects(catalog);
        VerifyStatsEffects(catalog);
    }

    private static void AddDefinitions(JsonArray cards, string definitions)
    {
        foreach (var row in JsonNode.Parse(definitions).AsArray())
            cards.Add(row.DeepClone());
    }

    private static void VerifyPowers(CampaignCardCatalog catalog)
    {
        var warrior = Start(catalog, CardClass.WARRIOR);
        UsePower(warrior, "CS2_102");
        Check(warrior.Player1.Hero.Armor == 2, "warrior gains two armor");

        var rogue = Start(catalog, CardClass.ROGUE);
        UsePower(rogue, "CS2_083b");
        var dagger = rogue.Player1.Hero.Weapon;
        Check(dagger?.Card.Id == "CS2_082" && dagger.AttackDamage == 1 && dagger.Durability == 2,
            "rogue equips the era's 1/2 dagger");

        var paladin = Start(catalog, CardClass.PALADIN);
        UsePower(paladin, "CS2_101");
        var recruit = paladin.Player1.BoardZone.Single();
        Check(recruit.Card.Id == "CS2_101t" && recruit.AttackDamage == 1 && recruit.Health == 1,
            "paladin summons a 1/1 recruit");

        var hunter = Start(catalog, CardClass.HUNTER);
        Summon(hunter.Player1, catalog, "CS2_052");
        var defender = Summon(hunter.Player2, catalog, "CS2_182");
        UsePower(hunter, "DS1h_292");
        Check(hunter.Player2.Hero.Damage == 2 && defender.Damage == 0,
            "hunter deals two to the enemy hero even with Spell Damage");

        var druid = Start(catalog, CardClass.DRUID);
        UsePower(druid, "CS2_017");
        Check(druid.Player1.Hero.AttackDamage == 1 && druid.Player1.Hero.Armor == 1,
            "druid gains one attack and one armor");
        NextTurn(druid);
        Check(druid.Player1.Hero.AttackDamage == 0 && druid.Player1.Hero.Armor == 1,
            "druid attack expires and armor persists");

        var warlock = Start(catalog, CardClass.WARLOCK);
        int handCount = warlock.Player1.HandZone.Count;
        UsePower(warlock, "CS2_056");
        Check(warlock.Player1.Hero.Damage == 2 && warlock.Player1.HandZone.Count == handCount + 1,
            "warlock pays two health and draws one card");

        var mage = Start(catalog, CardClass.MAGE);
        UsePower(mage, "CS2_034", mage.Player2.Hero);
        Check(mage.Player2.Hero.Damage == 1, "mage deals one damage to the selected target");

        var priest = Start(catalog, CardClass.PRIEST);
        var wounded = Summon(priest.Player1, catalog, "CS2_182");
        wounded.Damage = 3;
        UsePower(priest, "CS1h_001", wounded);
        Check(wounded.Damage == 1, "priest restores two health to the selected target");
    }

    private static void VerifyTotems(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.SHAMAN);
        var player = game.Player1;
        var totems = new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" };
        for (int i = 0; i < totems.Length; i++)
        {
            UsePower(game, "CS2_049");
            Check(player.BoardZone.Select(minion => minion.Card.Id).Distinct().Count() == i + 1,
                "Totemic Call only summons a missing totem");
            NextTurn(game);
        }
        Check(totems.ToHashSet().SetEquals(player.BoardZone.Select(minion => minion.Card.Id)),
            "Totemic Call uses the four historic totems");
        Check(!player.Options().Any(move => move is HeroPowerTask) && !game.Process(HeroPowerTask.Any(player)),
            "Totemic Call is unavailable while all four totems are alive");

        var removed = player.BoardZone.First(minion => minion.Card.Id == "CS2_050");
        player.GraveyardZone.Add(player.BoardZone.Remove(removed));
        while (!player.BoardZone.IsFull) Summon(player, catalog, "CS2_182");
        Check(!player.Options().Any(move => move is HeroPowerTask), "Totemic Call respects the board limit");
        var wounded = player.BoardZone.Last();
        player.GraveyardZone.Add(player.BoardZone.Remove(wounded));
        UsePower(game, "CS2_049");
        Check(player.BoardZone.Last().Card.Id == removed.Card.Id, "Totemic Call restores eligibility after a totem leaves");

        var friendly = player.BoardZone.First(minion => minion.Card.Id == "CS2_182");
        friendly.Damage = 2;
        var opposing = Summon(game.Player2, catalog, "CS2_182");
        opposing.Damage = 2;
        player.Hero.Damage = 2;
        Check(game.Process(EndTurnTask.Any(player)) && friendly.Damage == 1 && opposing.Damage == 2 && player.Hero.Damage == 2,
            "Healing Totem heals only friendly minions at the end of its owner's turn");
        Check(game.Process(EndTurnTask.Any(game.Player2)) && friendly.Damage == 1,
            "Healing Totem does not trigger on the opponent's turn");
    }

    private static void VerifySpells(CampaignCardCatalog catalog)
    {
        var draw = Start(catalog, CardClass.MAGE);
        var drawingPlayer = draw.Player1;
        int cards = drawingPlayer.DeckZone.Count;
        Check(draw.Process(PlayCardTask.Spell(drawingPlayer, Add(drawingPlayer, catalog, "CS2_023"))) &&
            drawingPlayer.DeckZone.Count == cards - 2, "Arcane Intellect draws two cards");
        Check(draw.Process(PlayCardTask.Spell(drawingPlayer, Add(drawingPlayer, catalog, "CS2_077"))) &&
            drawingPlayer.DeckZone.Count == cards - 6, "Sprint draws four cards for seven mana");

        var damage = Start(catalog, CardClass.ROGUE);
        var caster = damage.Player1;
        var victim = damage.Player2;
        Summon(caster, catalog, "CS2_052");
        Check(damage.Process(PlayCardTask.Spell(caster, Add(caster, catalog, "CS2_075"))) && victim.Hero.Damage == 4,
            "Sinister Strike deals three plus Spell Damage to the enemy hero");
        Check(damage.Process(PlayCardTask.SpellTarget(caster, Add(caster, catalog, "CS1_130"), victim.Hero)) &&
            victim.Hero.Damage == 7, "historical Holy Smite can target a hero and uses Spell Damage");

        var buffs = Start(catalog, CardClass.PRIEST);
        var owner = buffs.Player1;
        var minion = Summon(owner, catalog, "CS2_182");
        minion.Damage = 2;
        int deckCount = owner.DeckZone.Count;
        Check(buffs.Process(PlayCardTask.SpellTarget(owner, Add(owner, catalog, "CS2_004"), minion)) &&
            minion.Health == 5 && minion.Damage == 2 && owner.DeckZone.Count == deckCount - 1,
            "historical Power Word: Shield gives two Health and draws a card");
        Check(buffs.Process(PlayCardTask.SpellTarget(owner, Add(owner, catalog, "CS2_087"), minion)) && minion.AttackDamage == 7,
            "Blessing of Might gives three Attack");
    }

    private static void VerifyAuras(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.MAGE);
        var player = game.Player1;
        var ally = Summon(player, catalog, "CS2_182");
        var enemy = Summon(game.Player2, catalog, "CS2_182");
        var leader = (Minion)Add(player, catalog, "CS2_122");
        Check(game.Process(PlayCardTask.Minion(player, leader)) && ally.AttackDamage == 5 &&
            leader.AttackDamage == 2 && enemy.AttackDamage == 4, "Raid Leader buffs only other friendly minions");
        var champion = (Minion)Add(player, catalog, "CS2_222");
        Check(game.Process(PlayCardTask.Minion(player, champion)) && ally.AttackDamage == 6 && ally.Health == 6 &&
            champion.AttackDamage == 7 && champion.Health == 6 && enemy.Health == 5,
            "Stormwind Champion adds health and stacks with Raid Leader");

        NextTurn(game);
        champion.Damage = 5;
        UsePower(game, "CS2_034", champion);
        Check(champion.Zone.Type == Zone.GRAVEYARD && ally.AttackDamage == 5 && ally.Health == 5,
            "the fallen aura source removes its health and attack from other minions");
    }

    private static void VerifyDeathrattles(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.MAGE);
        var player = game.Player1;
        var hoarder = Summon(player, catalog, "EX1_096");
        int remaining = player.DeckZone.Count;
        UsePower(game, "CS2_034", hoarder);
        Check(hoarder.Zone.Type == Zone.GRAVEYARD && player.DeckZone.Count == remaining - 1,
            "Loot Hoarder draws one card when it dies");

        NextTurn(game);
        var gnome = Summon(player, catalog, "EX1_029");
        Summon(player, catalog, "CS2_052");
        UsePower(game, "CS2_034", gnome);
        Check(gnome.Zone.Type == Zone.GRAVEYARD && game.Player2.Hero.Damage == 2,
            "Leper Gnome deals two to the opponent without Spell Damage");

        NextTurn(game);
        var golem = Summon(player, catalog, "EX1_556");
        var right = Summon(player, catalog, "CS2_182");
        golem.Damage = golem.Health - 1;
        UsePower(game, "CS2_034", golem);
        var broken = player.BoardZone[1];
        Check(broken.Card.Id == "skele21" && broken.AttackDamage == 2 && broken.Health == 1 && player.BoardZone[2] == right,
            "Harvest Golem summons its 2/1 token in the death slot");

        NextTurn(game);
        var cairne = Summon(player, catalog, "EX1_110");
        cairne.Damage = cairne.Health - 1;
        UsePower(game, "CS2_034", cairne);
        var token = player.BoardZone.Last();
        Check(token.Card.Id == "EX1_110t" && token.AttackDamage == 4 && token.Health == 5,
            "Cairne summons the historic 4/5 token");
    }

    private static void VerifySecrets(CampaignCardCatalog catalog)
    {
        var barrier = Start(catalog, CardClass.MAGE);
        var owner = barrier.Player1;
        var enemy = barrier.Player2;
        var defender = Summon(owner, catalog, "CS2_182");
        var attacker = Summon(enemy, catalog, "CS2_182");
        var secondAttacker = Summon(enemy, catalog, "CS2_182");
        Check(barrier.Process(PlayCardTask.Spell(owner, Add(owner, catalog, "EX1_289"))) && owner.SecretZone.Count == 1,
            "Ice Barrier is armed");
        Check(barrier.Process(EndTurnTask.Any(owner)), "Ice Barrier is tested on the opponent's turn");
        Check(barrier.Process(MinionAttackTask.Any(enemy, attacker, defender)) && owner.SecretZone.Count == 1 && owner.Hero.Armor == 0,
            "attacking a minion does not reveal Ice Barrier");
        Check(barrier.Process(MinionAttackTask.Any(enemy, secondAttacker, owner.Hero)) && owner.SecretZone.Count == 0 &&
            owner.Hero.Armor == 4 && owner.Hero.Damage == 0, "Ice Barrier grants eight armor before taking four attack damage");

        var counter = Start(catalog, CardClass.MAGE);
        var secretOwner = counter.Player1;
        var opposingCaster = counter.Player2;
        var secret = Add(secretOwner, catalog, "EX1_287");
        Check(counter.Process(PlayCardTask.Spell(secretOwner, secret)), "Counterspell is armed");
        Check(counter.Process(PlayCardTask.Spell(secretOwner, Add(secretOwner, catalog, "CS2_023"))) && secretOwner.SecretZone.Count == 1,
            "the owner's spell leaves Counterspell armed");
        Check(counter.Process(EndTurnTask.Any(secretOwner)), "Counterspell is tested on the opponent's turn");
        opposingCaster.BaseMana = 10;
        int remaining = opposingCaster.DeckZone.Count;
        int mana = opposingCaster.RemainingMana;
        Check(counter.Process(PlayCardTask.Spell(opposingCaster, Add(opposingCaster, catalog, "CS2_023"))) &&
            opposingCaster.DeckZone.Count == remaining && opposingCaster.RemainingMana == mana - 3 && secretOwner.SecretZone.Count == 0,
            "Counterspell consumes the secret and cancels the spell after its mana is paid");
    }

    private static void VerifyFreeze(CampaignCardCatalog catalog)
    {
        var duel = Start(catalog, CardClass.MAGE);
        var caster = duel.Player1;
        var spellpower = Summon(caster, catalog, "CS2_052");
        var opponent = duel.Player2.Hero;
        Check(duel.Process(PlayCardTask.SpellTarget(caster, Add(caster, catalog, "CS2_024"), opponent)) &&
            opponent.Damage == 4 && opponent.IsFrozen, "Frostbolt damages and freezes the selected character");
        Check(duel.Process(PlayCardTask.SpellTarget(caster, Add(caster, catalog, "CS2_031"), spellpower)) &&
            spellpower.Damage == 0 && spellpower.IsFrozen, "Ice Lance freezes an unfrozen character without damaging it");
        Check(duel.Process(PlayCardTask.SpellTarget(caster, Add(caster, catalog, "CS2_031"), opponent)) &&
            opponent.Damage == 9, "Ice Lance deals four plus Spell Damage to a frozen character");

        var area = Start(catalog, CardClass.MAGE);
        var ally = Summon(area.Player1, catalog, "CS2_052");
        var first = Summon(area.Player2, catalog, "CS2_182");
        Check(area.Process(PlayCardTask.Spell(area.Player1, Add(area.Player1, catalog, "CS2_026"))) &&
            first.IsFrozen && first.Damage == 0 && !ally.IsFrozen && !area.Player2.Hero.IsFrozen,
            "Frost Nova freezes only opposing minions");
        var second = Summon(area.Player2, catalog, "CS2_182");
        Check(area.Process(PlayCardTask.Spell(area.Player1, Add(area.Player1, catalog, "CS2_028"))) &&
            first.Damage == 3 && second.Damage == 3 && second.IsFrozen && ally.Damage == 0 && area.Player2.Hero.Damage == 0,
            "Blizzard damages and freezes opposing minions with Spell Damage");

        var cone = Start(catalog, CardClass.MAGE);
        Summon(cone.Player1, catalog, "CS2_052");
        var line = Enumerable.Range(0, 4).Select(_ => Summon(cone.Player2, catalog, "CS2_182")).ToArray();
        Check(cone.Process(PlayCardTask.SpellTarget(cone.Player1, Add(cone.Player1, catalog, "EX1_275"), line[1])) &&
            line.Take(3).All(body => body.IsFrozen && body.Damage == 2) && !line[3].IsFrozen && line[3].Damage == 0,
            "Cone of Cold affects the selected minion and its immediate neighbors only");
    }

    private static void VerifyDamageAndRemoval(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.PRIEST);
        var caster = game.Player1;
        var enemy = game.Player2;
        var three = Summon(caster, catalog, "CS2_172");
        var four = Summon(enemy, catalog, "CS2_182");
        var five = Summon(enemy, catalog, "CS2_118");
        var pain = Add(caster, catalog, "CS2_234");
        var death = Add(caster, catalog, "EX1_622");
        Check(caster.Options().Where(move => move.Source == pain).Select(move => move.ActionTarget).SequenceEqual(new[] { three }) &&
            caster.Options().Where(move => move.Source == death).Select(move => move.ActionTarget).SequenceEqual(new[] { five }),
            "three is a valid target for Pain, five for Death, and four for neither spell");
        Check(game.Process(PlayCardTask.SpellTarget(caster, pain, three)) && three.Zone.Type == Zone.GRAVEYARD &&
            game.Process(PlayCardTask.SpellTarget(caster, death, five)) && five.Zone.Type == Zone.GRAVEYARD && four.Zone == enemy.BoardZone,
            "the selected minions are destroyed on either side of the board");

        var nova = Start(catalog, CardClass.PRIEST);
        Summon(nova.Player1, catalog, "CS2_052");
        var friendly = Summon(nova.Player1, catalog, "CS2_182");
        var opposing = Summon(nova.Player2, catalog, "CS2_182");
        friendly.Damage = nova.Player1.Hero.Damage = 3;
        Check(nova.Process(PlayCardTask.Spell(nova.Player1, Add(nova.Player1, catalog, "CS1_112"))) &&
            friendly.Damage == 1 && nova.Player1.Hero.Damage == 1 && opposing.Damage == 3 && nova.Player2.Hero.Damage == 3,
            "historical Holy Nova hits both opposing characters and heals both friendly characters");
    }

    private static void VerifyCompoundSpells(CampaignCardCatalog catalog)
    {
        foreach (var (id, hit) in new[] { ("EX1_278", 1), ("CS2_094", 3), ("EX1_173", 5) })
        {
            var game = Start(catalog, CardClass.MAGE);
            Summon(game.Player1, catalog, "CS2_052");
            int deck = game.Player1.DeckZone.Count;
            Cast(game, catalog, id, game.Player2.Hero);
            Check(game.Player1.DeckZone.Count == deck - 1 && game.Player2.Hero.Damage == hit + 1, id + " damages and draws");
        }
        foreach (var (id, hit) in new[] { ("CS2_061", 2), ("EX1_624", 5) })
        {
            var game = Start(catalog, CardClass.MAGE);
            Summon(game.Player1, catalog, "CS2_052");
            game.Player1.Hero.Damage = 10;
            Cast(game, catalog, id, game.Player2.Hero);
            Check(game.Player1.Hero.Damage == 10 - hit && game.Player2.Hero.Damage == hit + 1,
                id + " scales the damage but keeps its heal fixed");
        }
        foreach (var (id, friendlyMinion, friendlyHero, enemyMinion, enemyHero) in new[]
        {
            ("CS2_062", 4, 4, 4, 4), ("EX1_400", 2, 0, 2, 0), ("CS2_093", 0, 0, 3, 3), ("CS2_025", 0, 0, 2, 0)
        })
        {
            var game = Start(catalog, CardClass.MAGE);
            Summon(game.Player1, catalog, "CS2_052");
            var ally = Summon(game.Player1, catalog, "CS2_182");
            var opponent = Summon(game.Player2, catalog, "CS2_182");
            Cast(game, catalog, id);
            Check(ally.Damage == friendlyMinion && game.Player1.Hero.Damage == friendlyHero &&
                opponent.Damage == enemyMinion && game.Player2.Hero.Damage == enemyHero, id + " damages the intended group");
        }
        foreach (var (id, hit, targetMinion) in new[]
        {
            ("CS2_057", 4, true), ("DS1_185", 2, false), ("CS2_008", 1, false), ("EX1_279", 10, false)
        })
        {
            var game = Start(catalog, CardClass.MAGE);
            Summon(game.Player1, catalog, "CS2_052");
            ICharacter target = targetMinion ? Summon(game.Player2, catalog, "CS2_182") : game.Player2.Hero;
            Cast(game, catalog, id, target);
            Check(target.Damage == hit + 1, id + " adds Spell Damage to the archived base amount");
        }

        var restrictions = Start(catalog, CardClass.ROGUE);
        var priority = Summon(restrictions.Player2, catalog, "CS2_182");
        var wounded = Summon(restrictions.Player2, catalog, "CS2_182");
        wounded.Damage = 1;
        var backstab = Add(restrictions.Player1, catalog, "CS2_072");
        Check(restrictions.Player1.Options().Where(move => move.Source == backstab).Select(move => move.ActionTarget)
                .SequenceEqual(new[] { priority }) && restrictions.Process(PlayCardTask.SpellTarget(restrictions.Player1, backstab, priority)) &&
            priority.Damage == 2, "Backstab chooses only an undamaged minion");
        Cast(restrictions, catalog, "CS2_037", restrictions.Player2.Hero);
        Cast(restrictions, catalog, "DS1_233");
        Check(restrictions.Player2.Hero.IsFrozen && restrictions.Player2.Hero.Damage == 6,
            "Frost Shock freezes the enemy hero and the follow-up deals five damage");

        foreach (var (id, hit) in new[] { ("CS2_189", 1), ("CS2_141", 1), ("CS2_150", 2), ("CS2_042", 3) })
        {
            var game = Start(catalog, CardClass.MAGE);
            Summon(game.Player1, catalog, "CS2_052");
            Check(game.Process(PlayCardTask.MinionTarget(game.Player1, Add(game.Player1, catalog, id), game.Player2.Hero)) &&
                game.Player2.Hero.Damage == hit, id + " uses fixed Battlecry damage on a chosen target");
        }
    }

    private static void VerifyControlAndHealing(CampaignCardCatalog catalog)
    {
        var removal = Start(catalog, CardClass.DRUID);
        var first = Summon(removal.Player1, catalog, "CS2_182");
        int opponentDeck = removal.Player2.DeckZone.Count;
        Cast(removal, catalog, "EX1_161", first);
        Check(first.Zone.Type == Zone.GRAVEYARD && removal.Player2.DeckZone.Count == opponentDeck - 2,
            "Naturalize destroys the selected minion and draws for the other player");
        removal.Player1.Hero.Damage = 5;
        var second = Summon(removal.Player2, catalog, "CS2_182");
        Cast(removal, catalog, "EX1_309", second);
        Check(second.Zone.Type == Zone.GRAVEYARD && removal.Player1.Hero.Damage == 2, "Siphon Soul destroys the target and heals three");
        NextTurn(removal);
        var third = Summon(removal.Player2, catalog, "CS2_182");
        Cast(removal, catalog, "CS2_076", third);
        Check(third.Zone.Type == Zone.GRAVEYARD && removal.Player1.Hero.Damage == 2, "Assassinate destroys an enemy minion only");

        foreach (var (id, isSpell) in new[] { ("EX1_332", true), ("EX1_048", false), ("CS2_203", false) })
        {
            var game = Start(catalog, CardClass.MAGE);
            var gnome = Summon(game.Player2, catalog, "EX1_029");
            if (isSpell) Cast(game, catalog, id, gnome);
            else Check(game.Process(PlayCardTask.MinionTarget(game.Player1, Add(game.Player1, catalog, id), gnome)), id + " battlecry");
            UsePower(game, "CS2_034", gnome);
            Check(gnome.Zone.Type == Zone.GRAVEYARD && game.Player1.Hero.Damage == 0, id + " prevents the silenced Deathrattle");
        }

        var bounce = Start(catalog, CardClass.ROGUE);
        var enemyMinion = Summon(bounce.Player2, catalog, "CS2_182");
        Cast(bounce, catalog, "EX1_581", enemyMinion);
        Check(enemyMinion.Zone == bounce.Player2.HandZone, "Sap returns the selected enemy to the other player's hand");
        foreach (string id in new[] { "EX1_049", "EX1_057" })
        {
            var minion = Summon(bounce.Player1, catalog, "CS2_182");
            Check(bounce.Process(PlayCardTask.MinionTarget(bounce.Player1, Add(bounce.Player1, catalog, id), minion)) &&
                minion.Zone == bounce.Player1.HandZone, id + " returns the selected friendly minion to hand");
        }

        foreach (var (id, heal, isSpell) in new[]
        {
            ("CS2_007", 8, true), ("CS2_089", 6, true), ("CS2_117", 3, false), ("EX1_011", 2, false)
        })
        {
            var game = Start(catalog, CardClass.PRIEST);
            var target = game.Player2.Hero;
            target.Damage = 10;
            if (isSpell) Cast(game, catalog, id, target);
            else Check(game.Process(PlayCardTask.MinionTarget(game.Player1, Add(game.Player1, catalog, id), target)), id + " battlecry");
            Check(target.Damage == 10 - heal, id + " heals the chosen character");
        }
        foreach (var (id, heal) in new[] { ("CS2_088", 6), ("EX1_583", 4) })
        {
            var game = Start(catalog, CardClass.PRIEST);
            game.Player1.Hero.Damage = 10;
            Check(game.Process(PlayCardTask.Minion(game.Player1, Add(game.Player1, catalog, id))) &&
                game.Player1.Hero.Damage == 10 - heal, id + " heals the controller's hero");
        }

        var area = Start(catalog, CardClass.PRIEST);
        var ally = Summon(area.Player1, catalog, "CS2_182");
        var enemy = Summon(area.Player2, catalog, "CS2_182");
        ally.Damage = enemy.Damage = 4;
        area.Player1.Hero.Damage = 10;
        Check(area.Process(PlayCardTask.Minion(area.Player1, Add(area.Player1, catalog, "DS1_055"))) &&
            ally.Damage == 2 && area.Player1.Hero.Damage == 8 && enemy.Damage == 4, "Darkscale Healer heals only friendly characters");
        Cast(area, catalog, "EX1_621");
        Check(ally.Damage == 0 && enemy.Damage == 0 && area.Player1.Hero.Damage == 8, "Circle of Healing restores health on both boards");
        NextTurn(area);
        int deck = area.Player1.DeckZone.Count;
        Cast(area, catalog, "EX1_354", area.Player1.Hero);
        Check(area.Player1.Hero.Damage == 0 && area.Player1.DeckZone.Count == deck - 3, "Lay on Hands heals eight and draws three");
    }

    private static void VerifyTriggeredSpellBranches(CampaignCardCatalog catalog)
    {
        var conditional = Start(catalog, CardClass.WARLOCK);
        var survivor = Summon(conditional.Player2, catalog, "CS2_182");
        int deck = conditional.Player1.DeckZone.Count;
        Cast(conditional, catalog, "EX1_302", survivor);
        Check(survivor.Health == 4 && conditional.Player1.DeckZone.Count == deck, "Mortal Coil does not draw from a survivor");
        Cast(conditional, catalog, "EX1_302", Summon(conditional.Player2, catalog, "CS2_118"));
        Check(conditional.Player1.DeckZone.Count == deck - 1, "Mortal Coil draws when it kills");
        Cast(conditional, catalog, "EX1_391", survivor);
        Check(survivor.Health == 2 && conditional.Player1.DeckZone.Count == deck - 2, "Slam draws from a survivor");
        Cast(conditional, catalog, "EX1_391", survivor);
        Check(survivor.Zone.Type == Zone.GRAVEYARD && conditional.Player1.DeckZone.Count == deck - 2, "Slam does not draw when it kills");

        var missiles = Start(catalog, CardClass.MAGE);
        Summon(missiles.Player1, catalog, "CS2_052");
        Cast(missiles, catalog, "EX1_277");
        Check(missiles.Player2.Hero.Damage == 4, "Arcane Missiles adds one missile per point of Spell Damage");
        Cast(missiles, catalog, "EX1_384");
        Check(missiles.Player2.Hero.Damage == 13 && missiles.Player1.Hero.Damage == 0,
            "Avenging Wrath adds spell damage to the number of enemy hits");

        var bomberGame = Start(catalog, CardClass.MAGE);
        var bomber = (Minion)Add(bomberGame.Player1, catalog, "EX1_082");
        Check(bomberGame.Process(PlayCardTask.Minion(bomberGame.Player1, bomber)) && bomber.Damage == 0 &&
            bomberGame.Player1.Hero.Damage + bomberGame.Player2.Hero.Damage == 3, "the bomber distributes three damage to other characters");

        var damageCombo = Start(catalog, CardClass.ROGUE);
        Summon(damageCombo.Player1, catalog, "CS2_052");
        Cast(damageCombo, catalog, "EX1_124", damageCombo.Player2.Hero);
        Check(damageCombo.Player2.Hero.Damage == 3, "Eviscerate deals two plus Spell Damage as the first card");
        Cast(damageCombo, catalog, "EX1_124", damageCombo.Player2.Hero);
        Check(damageCombo.Player2.Hero.Damage == 8, "Eviscerate deals four plus Spell Damage when Combo is active");

        var buffCombo = Start(catalog, CardClass.ROGUE);
        var ally = Summon(buffCombo.Player1, catalog, "CS2_182");
        Cast(buffCombo, catalog, "CS2_073", ally);
        Check(ally.AttackDamage == 6, "Cold Blood adds two Attack as the first card");
        Cast(buffCombo, catalog, "CS2_073", ally);
        Check(ally.AttackDamage == 10, "Cold Blood adds four Attack when Combo is active");
    }

    private static void VerifyAdditionalBuffsAndDraw(CampaignCardCatalog catalog)
    {
        var stats = Start(catalog, CardClass.PALADIN);
        var target = Summon(stats.Player1, catalog, "CS2_182");
        Cast(stats, catalog, "CS2_092", target);
        Check(target.AttackDamage == 8 && target.Health == 9, "Blessing of Kings adds four Attack and Health");
        Cast(stats, catalog, "CS2_009", target);
        Check(target.AttackDamage == 10 && target.Health == 11 && target.HasTaunt, "Mark of the Wild adds two Attack and Health and Taunt");
        Cast(stats, catalog, "CS2_045", stats.Player1.Hero);
        Check(stats.Player1.Hero.AttackDamage == 3, "Rockbiter Weapon can grant temporary Attack to the hero");
        NextTurn(stats);
        Check(stats.Player1.Hero.AttackDamage == 0 && target.AttackDamage == 10, "temporary attack expires and permanent buffs persist");

        foreach (var (id, attack, health, temporary) in new[]
        {
            ("CS2_188", 2, 0, true), ("EX1_046", 2, 0, true), ("EX1_019", 1, 1, false), ("EX1_623", 0, 3, false)
        })
        {
            var game = Start(catalog, CardClass.MAGE);
            var ally = Summon(game.Player1, catalog, "CS2_182");
            Check(game.Process(PlayCardTask.MinionTarget(game.Player1, Add(game.Player1, catalog, id), ally)) &&
                ally.AttackDamage == 4 + attack && ally.Health == 5 + health, id + " buffs the chosen minion");
            NextTurn(game);
            Check(ally.AttackDamage == 4 + (temporary ? 0 : attack) && ally.Health == 5 + health, id + " has the correct duration");
        }
        foreach (var (id, attack, armor) in new[] { ("CS2_005", 2, 2), ("EX1_570", 4, 4), ("CS2_105", 4, 0) })
        {
            var game = Start(catalog, CardClass.DRUID);
            Cast(game, catalog, id);
            Check(game.Player1.Hero.AttackDamage == attack && game.Player1.Hero.Armor == armor, id + " buffs the hero");
            NextTurn(game);
            Check(game.Player1.Hero.AttackDamage == 0 && game.Player1.Hero.Armor == armor, id + " removes the attack after the turn");
        }

        var area = Start(catalog, CardClass.SHAMAN);
        var friendly = Summon(area.Player1, catalog, "CS2_182");
        var enemy = Summon(area.Player2, catalog, "CS2_182");
        Cast(area, catalog, "CS2_046");
        Check(friendly.AttackDamage == 7 && area.Player1.Hero.AttackDamage == 0 && enemy.AttackDamage == 4,
            "Bloodlust gives three Attack to friendly minions only");
        Cast(area, catalog, "CS2_011");
        Check(friendly.AttackDamage == 9 && area.Player1.Hero.AttackDamage == 2 && enemy.AttackDamage == 4,
            "Savage Roar gives two Attack to all friendly characters");
        NextTurn(area);
        Check(friendly.AttackDamage == 4 && area.Player1.Hero.AttackDamage == 0, "both area buffs expire");

        var keywords = Start(catalog, CardClass.PALADIN);
        var shield = Summon(keywords.Player1, catalog, "CS2_182");
        var secondShield = Summon(keywords.Player1, catalog, "CS2_182");
        Cast(keywords, catalog, "EX1_371", shield);
        Check(keywords.Process(PlayCardTask.MinionTarget(keywords.Player1, Add(keywords.Player1, catalog, "EX1_362"), secondShield)) &&
            shield.HasDivineShield && secondShield.HasDivineShield, "both Divine Shield effects attach to their targets");
        NextTurn(keywords);
        Cast(keywords, catalog, "CS2_039", shield);
        Check(keywords.Process(PlayCardTask.MinionTarget(keywords.Player1, Add(keywords.Player1, catalog, "EX1_587"), secondShield)) &&
            shield.HasWindfury && secondShield.HasWindfury, "both Windfury effects attach to their targets");

        foreach (string id in new[] { "CS2_147", "EX1_015", "EX1_284" })
        {
            var game = Start(catalog, CardClass.MAGE);
            int deck = game.Player1.DeckZone.Count;
            Check(game.Process(PlayCardTask.Minion(game.Player1, Add(game.Player1, catalog, id))) &&
                game.Player1.DeckZone.Count == deck - 1, id + " draws one card on play");
        }
        var draw = Start(catalog, CardClass.WARRIOR);
        int playerDeck = draw.Player1.DeckZone.Count;
        int opposingDeck = draw.Player2.DeckZone.Count;
        Check(draw.Process(PlayCardTask.Minion(draw.Player1, Add(draw.Player1, catalog, "EX1_050"))) &&
            draw.Player1.DeckZone.Count == playerDeck - 2 && draw.Player2.DeckZone.Count == opposingDeck - 2,
            "Coldlight Oracle draws two cards for each player");
        Cast(draw, catalog, "EX1_606");
        Check(draw.Player1.Hero.Armor == 5 && draw.Player1.DeckZone.Count == playerDeck - 3, "Shield Block gains five armor and draws a card");
        draw.Player1.Hero.Damage = Summon(draw.Player1, catalog, "CS2_182").Damage = 1;
        Summon(draw.Player2, catalog, "CS2_182").Damage = 1;
        Cast(draw, catalog, "EX1_392");
        Check(draw.Player1.DeckZone.Count == playerDeck - 5 && draw.Player2.DeckZone.Count == opposingDeck - 2,
            "Battle Rage counts the friendly hero and damaged minion but no enemy");
    }

    private static void VerifyClassicChoices(CampaignCardCatalog catalog)
    {
        var wrath = Start(catalog, CardClass.DRUID);
        var wrathTarget = Summon(wrath.Player2, catalog, "CS2_182");
        var wrathCard = Add(wrath.Player1, catalog, "EX1_154");
        Check(!wrath.Process(PlayCardTask.Spell(wrath.Player1, wrathCard)) &&
            !wrath.Process(PlayCardTask.SpellTarget(wrath.Player1, wrathCard, wrath.Player2.Hero, 1)),
            "Wrath requires a choice and both choices require a minion");
        int deck = wrath.Player1.DeckZone.Count;
        Choose(wrath, catalog, "EX1_154", 1, wrathTarget);
        Check(wrathTarget.Damage == 3 && wrath.Player1.DeckZone.Count == deck, "Wrath damage choice");
        Choose(wrath, catalog, "EX1_154", 2, wrathTarget);
        Check(wrathTarget.Damage == 4 && wrath.Player1.DeckZone.Count == deck - 1, "Wrath draw choice");

        var buffs = Start(catalog, CardClass.DRUID);
        var ally = Summon(buffs.Player1, catalog, "CS2_182");
        var enemy = Summon(buffs.Player2, catalog, "CS2_182");
        Choose(buffs, catalog, "EX1_155", 1, ally);
        Choose(buffs, catalog, "EX1_155", 2, ally);
        Check(ally.AttackDamage == 8 && ally.Health == 9 && ally.HasTaunt, "Mark of Nature grants the selected stats and Taunt");
        Choose(buffs, catalog, "EX1_160", 1);
        var panther = buffs.Player1.BoardZone.Last();
        Check(panther.Card.Id == "EX1_160t" && panther.AttackDamage == 3 && panther.Health == 2, "Power of the Wild summons the classic Panther");
        NextTurn(buffs);
        Choose(buffs, catalog, "EX1_160", 2);
        Check(ally.AttackDamage == 9 && ally.Health == 10 && panther.AttackDamage == 4 && panther.Health == 3 &&
            enemy.AttackDamage == 4 && enemy.Health == 5, "Power of the Wild buffs only friendly minions");

        var nourish = Start(catalog, CardClass.DRUID);
        nourish.Player1.BaseMana = 5;
        int before = nourish.Player1.DeckZone.Count;
        Choose(nourish, catalog, "EX1_164", 1);
        Check(nourish.Player1.BaseMana == 7 && nourish.Player1.RemainingMana == 2 && nourish.Player1.DeckZone.Count == before,
            "Nourish costs five and grants two full mana crystals");
        NextTurn(nourish);
        before = nourish.Player1.DeckZone.Count;
        Choose(nourish, catalog, "EX1_164", 2);
        Check(nourish.Player1.DeckZone.Count == before - 3, "Nourish draws three cards");

        var keeper = Start(catalog, CardClass.DRUID);
        var silenced = Summon(keeper.Player2, catalog, "EX1_tk11");
        Choose(keeper, catalog, "EX1_166", 1, keeper.Player2.Hero);
        Choose(keeper, catalog, "EX1_166", 2, silenced);
        Check(keeper.Player2.Hero.Damage == 2 && silenced.IsSilenced && !silenced.HasTaunt, "Keeper resolves damage to a character or Silence on a minion");

        var protector = Start(catalog, CardClass.DRUID);
        Choose(protector, catalog, "EX1_178", 1);
        var rooted = protector.Player1.BoardZone.Last();
        Check(rooted.AttackDamage == 5 && rooted.Health == 10 && rooted.HasTaunt, "Ancient of War applies health and Taunt to itself");
        NextTurn(protector);
        Choose(protector, catalog, "EX1_178", 2);
        var uprooted = protector.Player1.BoardZone.Last();
        Check(uprooted.AttackDamage == 10 && uprooted.Health == 5 && !uprooted.HasTaunt, "Ancient of War applies Attack to itself");

        var cenarius = Start(catalog, CardClass.DRUID);
        var friend = Summon(cenarius.Player1, catalog, "CS2_182");
        Choose(cenarius, catalog, "EX1_573", 1);
        Check(friend.AttackDamage == 6 && friend.Health == 7 && cenarius.Player1.BoardZone.Last().AttackDamage == 5,
            "Cenarius buffs other friendly minions and leaves its own Attack unchanged");
        NextTurn(cenarius);
        Choose(cenarius, catalog, "EX1_573", 2);
        Check(cenarius.Player1.BoardZone.Count(token => token.Card.Id == "EX1_573t" && token.AttackDamage == 2 && token.Health == 2 && token.HasTaunt) == 2,
            "Cenarius summons two historical Treants");

        var starfall = Start(catalog, CardClass.DRUID);
        var protectedAlly = Summon(starfall.Player1, catalog, "CS2_182");
        var first = Summon(starfall.Player2, catalog, "CS2_182");
        var second = Summon(starfall.Player2, catalog, "CS2_182");
        Choose(starfall, catalog, "NEW1_007", 1);
        Check(first.Damage == 2 && second.Damage == 2 && protectedAlly.Damage == 0 && starfall.Player2.Hero.Damage == 0,
            "Starfall area choice damages enemy minions only");
        Choose(starfall, catalog, "NEW1_007", 2, first);
        Check(first.Zone.Type == Zone.GRAVEYARD && second.Damage == 2, "Starfall single-target choice deals five to the selected minion");

        var lore = Start(catalog, CardClass.DRUID);
        before = lore.Player1.DeckZone.Count;
        Choose(lore, catalog, "NEW1_008", 1);
        Check(lore.Player1.DeckZone.Count == before - 2, "Ancient of Lore draws two cards");
        NextTurn(lore);
        lore.Player1.Hero.Damage = 8;
        Choose(lore, catalog, "NEW1_008", 2, lore.Player1.Hero);
        Check(lore.Player1.Hero.Damage == 3, "Ancient of Lore heals five in build 5834");
    }

    private static void VerifyClassicSummons(CampaignCardCatalog catalog)
    {
        var images = Start(catalog, CardClass.MAGE);
        Cast(images, catalog, "CS2_027");
        Check(images.Player1.BoardZone.Count == 2 && images.Player1.BoardZone.All(token =>
            token.Card.Id == "CS2_mirror" && token.AttackDamage == 0 && token.Health == 2 && token.HasTaunt), "Mirror Image summons two classic tokens");

        foreach (var (id, token, attack, health) in new[]
        {
            ("CS2_151", "CS2_152", 2, 2), ("CS2_196", "CS2_boar", 1, 1),
            ("EX1_025", "EX1_025t", 2, 1), ("EX1_506", "EX1_506a", 1, 1)
        })
        {
            var game = Start(catalog, CardClass.MAGE);
            var ally = Summon(game.Player1, catalog, "CS2_182");
            var body = Add(game.Player1, catalog, id);
            Check(game.Process(PlayCardTask.Any(game.Player1, body, zonePosition: 0)) && game.Player1.BoardZone[0] == body &&
                game.Player1.BoardZone[1] is { } summon && summon.Card.Id == token && summon.AttackDamage == attack &&
                summon.Health == health && game.Player1.BoardZone[2] == ally, id + " summons its historical token immediately to its right");
        }

        var whelps = Start(catalog, CardClass.MAGE);
        var leeroy = Add(whelps.Player1, catalog, "EX1_116");
        Check(whelps.Process(PlayCardTask.Minion(whelps.Player1, leeroy)) && !leeroy.IsExhausted &&
            whelps.Player2.BoardZone.Count == 2 && whelps.Player2.BoardZone.All(token => token.Card.Id == "EX1_116t" &&
                token.AttackDamage == 1 && token.Health == 1), "Leeroy has Charge and summons two Whelps for the opponent");

        var onyxia = Start(catalog, CardClass.MAGE);
        Check(onyxia.Process(PlayCardTask.Minion(onyxia.Player1, Add(onyxia.Player1, catalog, "EX1_562"))) &&
            onyxia.Player1.BoardZone.Count == 7 && onyxia.Player1.BoardZone[3].Card.Id == "EX1_562" &&
            onyxia.Player1.BoardZone.Count(token => token.Card.Id == "EX1_116t") == 6, "Onyxia fills available space on both sides of herself");

        var wolves = Start(catalog, CardClass.SHAMAN);
        Cast(wolves, catalog, "EX1_248");
        Check(wolves.Player1.OverloadOwed == 2 && wolves.Player1.BoardZone.Count == 2 && wolves.Player1.BoardZone.All(token =>
            token.Card.Id == "EX1_tk11" && token.AttackDamage == 2 && token.Health == 3 && token.HasTaunt), "Feral Spirit has historical Overload and both wolves");
        NextTurn(wolves);
        Check(wolves.Player1.OverloadLocked == 2, "Feral Spirit locks two crystals on the next turn");

        var companions = new HashSet<string>();
        for (int seed = 1; seed <= 24 && companions.Count < 3; seed++)
        {
            var hunt = Start(catalog, CardClass.HUNTER, seed);
            var ally = Summon(hunt.Player1, catalog, "CS2_182");
            Cast(hunt, catalog, "NEW1_031");
            var beast = hunt.Player1.BoardZone.Last();
            Check(beast.Card[GameTag.CARDRACE] == (int)Race.BEAST && (beast.Card.Id switch
            {
                "NEW1_032" => beast.AttackDamage == 4 && beast.Health == 4 && beast.HasTaunt,
                "NEW1_033" => beast.AttackDamage == 2 && beast.Health == 4 && ally.AttackDamage == 5,
                "NEW1_034" => beast.AttackDamage == 4 && beast.Health == 2 && beast.HasCharge,
                _ => false
            }), "Animal Companion summons a historical Beast with its keyword or aura");
            companions.Add(beast.Card.Id);
        }
        Check(companions.Count == 3, "Animal Companion can reach all three outcomes");

        var axe = Start(catalog, CardClass.WARRIOR);
        Check(axe.Process(PlayCardTask.Minion(axe.Player1, Add(axe.Player1, catalog, "EX1_398"))) &&
            axe.Player1.Hero.Weapon is { } weapon && weapon.Card.Id == "EX1_398t" && weapon.AttackDamage == 2 && weapon.Durability == 2,
            "Arathi Weaponsmith equips the classic Battle Axe");
    }

    private static void VerifyClassicTurnTriggers(CampaignCardCatalog catalog)
    {
        foreach (var (id, attack, health) in new[] { ("CS2_059", 0, 1), ("EX1_004", 0, 1), ("NEW1_037", 1, 0) })
        {
            var game = Start(catalog, CardClass.MAGE);
            var source = Summon(game.Player1, catalog, id);
            var ally = Summon(game.Player1, catalog, "CS2_182");
            var enemy = Summon(game.Player2, catalog, "CS2_182");
            int sourceAttack = source.AttackDamage;
            int sourceHealth = source.Health;
            NextTurn(game);
            Check(source.AttackDamage == sourceAttack && source.Health == sourceHealth &&
                ally.AttackDamage == 4 + attack && ally.Health == 5 + health && enemy.AttackDamage == 4 && enemy.Health == 5,
                id + " buffs a different friendly minion at the end of the owner's turn");
        }

        var sea = Start(catalog, CardClass.MAGE);
        var raider = Summon(sea.Player1, catalog, "EX1_102");
        NextTurn(sea);
        Check(sea.Player2.Hero.Damage == 2 && sea.Player1.Hero.Damage == 0 && raider.Damage == 0,
            "Demolisher deals two to one enemy at the start of the owner's turn");

        var inferno = Start(catalog, CardClass.MAGE);
        var baron = Summon(inferno.Player1, catalog, "EX1_249");
        var survivor = Summon(inferno.Player2, catalog, "CS2_182");
        NextTurn(inferno);
        Check(inferno.Player1.Hero.Damage == 2 && inferno.Player2.Hero.Damage == 2 && survivor.Damage == 2 && baron.Damage == 0,
            "Baron Geddon damages every other character once at the end of the owner's turn");

        var secret = Start(catalog, CardClass.MAGE);
        var arcanist = Summon(secret.Player1, catalog, "EX1_274");
        NextTurn(secret);
        Check(arcanist.AttackDamage == 3 && arcanist.Health == 3, "Ethereal Arcanist requires an active friendly secret");
        Cast(secret, catalog, "EX1_289");
        NextTurn(secret);
        Check(arcanist.AttackDamage == 5 && arcanist.Health == 5, "Ethereal Arcanist gains two of each stat");

        var ragnaros = Start(catalog, CardClass.MAGE);
        var firelord = Summon(ragnaros.Player1, catalog, "EX1_298");
        NextTurn(ragnaros);
        Check(firelord[GameTag.CANT_ATTACK] == 1 && ragnaros.Player2.Hero.Damage == 8 && ragnaros.Player1.Hero.Damage == 0,
            "Ragnaros cannot attack and hits one enemy for eight on the owner's turn end");

        var tide = Start(catalog, CardClass.SHAMAN);
        Summon(tide.Player1, catalog, "EX1_575");
        int deck = tide.Player1.DeckZone.Count;
        Check(tide.Process(EndTurnTask.Any(tide.Player1)) && tide.Player1.DeckZone.Count == deck - 1,
            "Mana Tide Totem draws during the owner's end turn");

        var imps = Start(catalog, CardClass.MAGE);
        var master = Summon(imps.Player1, catalog, "EX1_597");
        NextTurn(imps);
        Check(master.Damage == 1 && imps.Player1.BoardZone[1] is { } imp && imp.Card.Id == "EX1_598" &&
            imp.AttackDamage == 1 && imp.Health == 1, "Imp Master damages itself and summons a 1/1 Imp");

        var doom = Start(catalog, CardClass.MAGE);
        Summon(doom.Player1, catalog, "NEW1_021");
        Summon(doom.Player2, catalog, "CS2_182");
        Check(doom.Process(EndTurnTask.Any(doom.Player1)) && doom.Player2.BoardZone.Count == 1,
            "Doomsayer waits for the owner's turn");
        Check(doom.Process(EndTurnTask.Any(doom.Player2)) && doom.Player1.BoardZone.Count == 0 && doom.Player2.BoardZone.Count == 0,
            "Doomsayer destroys all minions including itself");

        var gronn = Start(catalog, CardClass.MAGE);
        var gruul = Summon(gronn.Player1, catalog, "NEW1_038");
        NextTurn(gronn);
        Check(gruul.AttackDamage == 9 && gruul.Health == 9, "Gruul grows at the end of both players' turns");

        var hogger = Start(catalog, CardClass.MAGE);
        Summon(hogger.Player1, catalog, "NEW1_040");
        NextTurn(hogger);
        Check(hogger.Player1.BoardZone.Count == 2 && hogger.Player1.BoardZone.Last() is { } gnoll &&
            gnoll.Card.Id == "NEW1_040t" && gnoll.AttackDamage == 2 && gnoll.Health == 2 && gnoll.HasTaunt,
            "Hogger summons one 2/2 Taunt Gnoll per own turn");
    }

    private static void VerifyClassicPlayTriggers(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.MAGE);
        var player = game.Player1;
        var adventurer = Summon(player, catalog, "EX1_044");
        var manaAddict = Summon(player, catalog, "EX1_055");
        Summon(player, catalog, "EX1_095");
        var wyrm = Summon(player, catalog, "NEW1_012");
        Summon(player, catalog, "EX1_559");
        Summon(player, catalog, "NEW1_026");
        var opponentWyrm = Summon(game.Player2, catalog, "NEW1_012");
        int deck = player.DeckZone.Count;
        Cast(game, catalog, "GAME_005");
        Check(adventurer.AttackDamage == 3 && adventurer.Health == 3 && manaAddict.AttackDamage == 3 &&
            wyrm.AttackDamage == 2 && opponentWyrm.AttackDamage == 1 && player.DeckZone.Count == deck - 1 &&
            player.HandZone.Any(card => ReferenceEquals(card.Card, catalog.FromId("CS2_029"))) &&
            player.BoardZone.Last() is { } apprentice && apprentice.Card.Id == "NEW1_026t" && apprentice.AttackDamage == 1 && apprentice.Health == 1,
            "playing a spell activates friendly spell and card triggers and creates scoped tokens");
        NextTurn(game);
        Check(manaAddict.AttackDamage == 1 && wyrm.AttackDamage == 2, "Mana Addict's bonus expires and Mana Wyrm's remains");

        var overloaded = Start(catalog, CardClass.SHAMAN);
        var unbound = Summon(overloaded.Player1, catalog, "EX1_258");
        Cast(overloaded, catalog, "GAME_005");
        Check(unbound.AttackDamage == 2 && unbound.Health == 4, "Unbound Elemental ignores cards without Overload");
        Cast(overloaded, catalog, "EX1_248");
        Check(unbound.AttackDamage == 3 && unbound.Health == 5, "Unbound Elemental grows once per Overload card");

        var secrets = Start(catalog, CardClass.MAGE);
        var first = Summon(secrets.Player1, catalog, "EX1_080");
        var second = Summon(secrets.Player2, catalog, "EX1_080");
        Cast(secrets, catalog, "GAME_005");
        Check(first.AttackDamage == 1 && second.AttackDamage == 1, "Secretkeepers ignore other spells");
        Cast(secrets, catalog, "EX1_289");
        Check(first.AttackDamage == 2 && first.Health == 3 && second.AttackDamage == 2 && second.Health == 3,
            "Secretkeeper can grow from either player's secrets");

        var flame = Start(catalog, CardClass.MAGE);
        Summon(flame.Player1, catalog, "EX1_614");
        Cast(flame, catalog, "GAME_005");
        Check(flame.Player1.BoardZone[1] is { } token && token.Card.Id == "EX1_614t" && token.AttackDamage == 2 && token.Health == 1,
            "Illidan summons a scoped 2/1 Flame when a card is played");
    }

    private static void VerifyClassicBoardTriggers(CampaignCardCatalog catalog)
    {
        var heals = Start(catalog, CardClass.PRIEST);
        Summon(heals.Player1, catalog, "CS2_235");
        var warden = Summon(heals.Player1, catalog, "EX1_001");
        var enemy = Summon(heals.Player2, catalog, "CS2_182");
        enemy.Damage = 1;
        heals.Player1.Hero.Damage = 1;
        int deck = heals.Player1.DeckZone.Count;
        UsePower(heals, "CS1h_001", enemy);
        Check(warden.AttackDamage == 3 && heals.Player1.DeckZone.Count == deck - 1 && enemy.Damage == 0,
            "Cleric and Lightwarden trigger from healing an opposing minion");
        NextTurn(heals);
        deck = heals.Player1.DeckZone.Count;
        UsePower(heals, "CS1h_001", heals.Player1.Hero);
        Check(warden.AttackDamage == 5 && heals.Player1.DeckZone.Count == deck,
            "Lightwarden also triggers from healing a hero");

        var damage = Start(catalog, CardClass.MAGE);
        var acolyte = Summon(damage.Player1, catalog, "EX1_007");
        var berserker = Summon(damage.Player1, catalog, "EX1_399");
        Summon(damage.Player1, catalog, "EX1_402");
        var frothing = Summon(damage.Player1, catalog, "EX1_604");
        var enemyMinion = Summon(damage.Player2, catalog, "CS2_182");
        deck = damage.Player1.DeckZone.Count;
        Cast(damage, catalog, "EX1_400");
        Check(acolyte.Damage == 1 && damage.Player1.DeckZone.Count == deck - 1 && berserker.AttackDamage == 5 &&
            damage.Player1.Hero.Armor == 4 && frothing.AttackDamage == 7 && enemyMinion.Damage == 1,
            "damage triggers count every relevant minion and Armorsmith excludes the opposing side");

        var beasts = Start(catalog, CardClass.HUNTER);
        Summon(beasts.Player1, catalog, "CS2_237");
        deck = beasts.Player1.DeckZone.Count;
        Cast(beasts, catalog, "NEW1_031");
        Check(beasts.Player1.DeckZone.Count == deck - 1, "Starving Buzzard sees a Beast summoned by a spell");
        Check(beasts.Process(PlayCardTask.Minion(beasts.Player1, Add(beasts.Player1, catalog, "CS2_172"))) &&
            beasts.Player1.DeckZone.Count == deck - 2, "Starving Buzzard also sees a Beast played from hand");

        var murlocs = Start(catalog, CardClass.MAGE);
        var tidecaller = Summon(murlocs.Player1, catalog, "EX1_509");
        Check(murlocs.Process(PlayCardTask.Minion(murlocs.Player1, Add(murlocs.Player1, catalog, "EX1_506"))) &&
            tidecaller.AttackDamage == 3, "Murloc Tidecaller sees the allied Tidehunter and its token");
        Check(murlocs.Process(EndTurnTask.Any(murlocs.Player1)), "pass the turn to the opposing Murloc player");
        var scout = Add(murlocs.Player2, catalog, "EX1_506a");
        Check(murlocs.Process(PlayCardTask.Minion(murlocs.Player2, scout)) && tidecaller.AttackDamage == 4,
            "Murloc Tidecaller counts opposing Murlocs in build 5834");

        var deaths = Start(catalog, CardClass.MAGE);
        var hyena = Summon(deaths.Player1, catalog, "EX1_531");
        Summon(deaths.Player1, catalog, "EX1_595");
        var ghoul = Summon(deaths.Player1, catalog, "tt_004");
        Summon(deaths.Player1, catalog, "CS2_boar");
        Summon(deaths.Player2, catalog, "CS2_boar");
        deck = deaths.Player1.DeckZone.Count;
        Cast(deaths, catalog, "EX1_400");
        Check(hyena.AttackDamage == 4 && hyena.BaseHealth == 3 && ghoul.AttackDamage == 4 && deaths.Player1.DeckZone.Count == deck - 1,
            "Hyena and Cult Master count friendly deaths and Flesheating Ghoul counts both sides");
    }

    private static void VerifyClassicAuras(CampaignCardCatalog catalog)
    {
        foreach (var (id, bonus) in new[] { ("EX1_162", 1), ("EX1_565", 2) })
        {
            var game = Start(catalog, CardClass.SHAMAN);
            var far = Summon(game.Player1, catalog, "CS2_182");
            var left = Summon(game.Player1, catalog, "CS2_182");
            var right = Summon(game.Player1, catalog, "CS2_182");
            var enemy = Summon(game.Player2, catalog, "CS2_182");
            var source = Add(game.Player1, catalog, id);
            Check(game.Process(PlayCardTask.Any(game.Player1, source, zonePosition: 2)) &&
                left.AttackDamage == 4 + bonus && right.AttackDamage == 4 + bonus && far.AttackDamage == 4 && enemy.AttackDamage == 4,
                id + " buffs exactly the adjacent pair");
            Cast(game, catalog, "EX1_332", (Minion)source);
            Check(left.AttackDamage == 4 && right.AttackDamage == 4, id + " stops buffing its neighbors after being silenced");
        }

        var hunt = Start(catalog, CardClass.HUNTER);
        var beast = Summon(hunt.Player1, catalog, "CS2_172");
        var normal = Summon(hunt.Player1, catalog, "CS2_182");
        var enemyBeast = Summon(hunt.Player2, catalog, "CS2_172");
        var wolf = (Minion)Add(hunt.Player1, catalog, "DS1_175");
        Check(hunt.Process(PlayCardTask.Minion(hunt.Player1, wolf)) && beast.AttackDamage == 4 && wolf.AttackDamage == 1 &&
            normal.AttackDamage == 4 && enemyBeast.AttackDamage == 3, "Timber Wolf buffs other friendly Beasts only");
        var rhino = (Minion)Add(hunt.Player1, catalog, "DS1_178");
        Check(hunt.Process(PlayCardTask.Minion(hunt.Player1, rhino)) && rhino.HasCharge && wolf.HasCharge && beast.HasCharge &&
            !normal.HasCharge && !enemyBeast.HasCharge, "Tundra Rhino grants Charge to itself and friendly Beasts");

        var murlocs = Start(catalog, CardClass.MAGE);
        var leader = (Minion)Add(murlocs.Player1, catalog, "EX1_507");
        var oracle = (Minion)Add(murlocs.Player1, catalog, "EX1_508");
        var opposingMurloc = Summon(murlocs.Player2, catalog, "EX1_506a");
        var opposingOther = Summon(murlocs.Player2, catalog, "CS2_182");
        Check(murlocs.Process(PlayCardTask.Minion(murlocs.Player1, leader)) && leader.AttackDamage == 3 && leader.Health == 3 &&
            opposingMurloc.AttackDamage == 3 && opposingMurloc.Health == 2, "classic Murloc Warleader grants +2/+1 to opposing Murlocs too");
        Check(murlocs.Process(PlayCardTask.Minion(murlocs.Player1, oracle)) && leader.AttackDamage == 4 && oracle.AttackDamage == 3 &&
            opposingMurloc.AttackDamage == 4 && opposingMurloc.Health == 2 && opposingOther.AttackDamage == 4,
            "the two Murloc auras apply on both sides and exclude their owners");
        Check(murlocs.Process(EndTurnTask.Any(murlocs.Player1)), "pass to the opposing Murloc player");
        var newcomer = (Minion)Add(murlocs.Player2, catalog, "EX1_506a");
        murlocs.Player2.BaseMana = 10;
        Check(murlocs.Process(PlayCardTask.Minion(murlocs.Player2, newcomer)) && newcomer.AttackDamage == 4 && newcomer.Health == 2,
            "Murloc auras apply immediately to an opposing minion played afterward");
        Check(murlocs.Process(EndTurnTask.Any(murlocs.Player2)), "pass to the owner of the auras");
        Cast(murlocs, catalog, "EX1_332", leader);
        Check(oracle.AttackDamage == 1 && opposingMurloc.AttackDamage == 2 && opposingMurloc.Health == 1 && newcomer.Health == 1,
            "both sides lose a Murloc aura after Silence");

        var pirates = Start(catalog, CardClass.ROGUE);
        var ally = (Minion)Add(pirates.Player1, catalog, "CS2_146");
        var opponentPirate = Summon(pirates.Player2, catalog, "CS2_146");
        Check(pirates.Process(PlayCardTask.Minion(pirates.Player1, ally)) && !ally.HasCharge,
            "Southsea Deckhand has no Charge without a weapon");
        var captain = (Minion)Add(pirates.Player1, catalog, "NEW1_027");
        Check(pirates.Process(PlayCardTask.Minion(pirates.Player1, captain)) && ally.AttackDamage == 3 && ally.Health == 2 &&
            captain.AttackDamage == 3 && captain.Health == 3 && opponentPirate.AttackDamage == 2, "Captain buffs only other friendly Pirates");
        UsePower(pirates, "CS2_083b");
        Check(ally.HasCharge && !opponentPirate.HasCharge, "Deckhand gains Charge from the owner's weapon");

        var costs = Start(catalog, CardClass.MAGE);
        var friendSpell = Add(costs.Player1, catalog, "CS2_023");
        var enemySpell = Add(costs.Player2, catalog, "CS2_023");
        var friendMinion = Add(costs.Player1, catalog, "CS2_182");
        var enemyMinion = Add(costs.Player2, catalog, "CS2_182");
        var apprentice = (Minion)Add(costs.Player1, catalog, "EX1_608");
        Check(costs.Process(PlayCardTask.Minion(costs.Player1, apprentice)) && friendSpell.Cost == 2 && enemySpell.Cost == 3 &&
            friendMinion.Cost == 4 && enemyMinion.Cost == 4, "Sorcerer's Apprentice discounts only friendly spells");
        var venturer = Add(costs.Player1, catalog, "CS2_227");
        Check(costs.Process(PlayCardTask.Minion(costs.Player1, venturer)) && friendMinion.Cost == 7 && enemyMinion.Cost == 4 &&
            friendSpell.Cost == 2, "Venture Co. Mercenary adds three to friendly minions only");
        NextTurn(costs);
        var wraith = Add(costs.Player1, catalog, "EX1_616");
        Check(costs.Process(PlayCardTask.Minion(costs.Player1, wraith)) && friendMinion.Cost == 8 && enemyMinion.Cost == 5 &&
            friendSpell.Cost == 2 && enemySpell.Cost == 3, "Mana Wraith adds one to both players' minions");
        Cast(costs, catalog, "EX1_332", apprentice);
        Check(friendSpell.Cost == 3 && friendMinion.Cost == 8 && enemyMinion.Cost == 5,
            "removing one cost modifier leaves the others in place");
    }

    private static void VerifyClassicRemoval(CampaignCardCatalog catalog)
    {
        var removal = Start(catalog, CardClass.WARRIOR);
        var enemy = Summon(removal.Player2, catalog, "CS2_182");
        var ally = Summon(removal.Player1, catalog, "CS2_182");
        ally.Damage = 1;
        var execute = Add(removal.Player1, catalog, "CS2_108");
        Check(!removal.Process(PlayCardTask.SpellTarget(removal.Player1, execute, ally)) &&
            !removal.Process(PlayCardTask.SpellTarget(removal.Player1, execute, enemy)), "Execute requires a damaged enemy minion");
        enemy.Damage = 1;
        Check(removal.Process(PlayCardTask.SpellTarget(removal.Player1, execute, enemy)) && enemy.Zone.Type == Zone.GRAVEYARD,
            "Execute destroys a damaged enemy minion");
        var taunt = Summon(removal.Player2, catalog, "EX1_tk11");
        var giant = Summon(removal.Player2, catalog, "EX1_298");
        var blackKnight = Add(removal.Player1, catalog, "EX1_002");
        Check(!removal.Process(PlayCardTask.MinionTarget(removal.Player1, blackKnight, giant)) &&
            removal.Process(PlayCardTask.MinionTarget(removal.Player1, blackKnight, taunt)) && taunt.Zone.Type == Zone.GRAVEYARD,
            "The Black Knight can only destroy an enemy Taunt minion");
        var hunter = Add(removal.Player1, catalog, "EX1_005");
        Check(!removal.Process(PlayCardTask.MinionTarget(removal.Player1, hunter, ally)) &&
            removal.Process(PlayCardTask.MinionTarget(removal.Player1, hunter, giant)) && giant.Zone.Type == Zone.GRAVEYARD,
            "Big Game Hunter destroys a minion with at least seven Attack");

        var freeze = Start(catalog, CardClass.MAGE);
        Check(freeze.Process(PlayCardTask.MinionTarget(freeze.Player1, Add(freeze.Player1, catalog, "EX1_283"), freeze.Player2.Hero)) &&
            freeze.Player2.Hero.IsFrozen && freeze.Player2.Hero.Damage == 0, "Frost Elemental can freeze a hero without damaging it");

        var ooze = Start(catalog, CardClass.ROGUE);
        UsePower(ooze, "CS2_083b");
        Check(ooze.Process(EndTurnTask.Any(ooze.Player1)), "pass to the Ooze player");
        ooze.Player2.BaseMana = 10;
        var axe = Add(ooze.Player2, catalog, "EX1_398");
        Check(ooze.Process(PlayCardTask.Minion(ooze.Player2, axe)) && ooze.Player2.Hero.Weapon != null,
            "both sides have weapons for the removal check");
        var body = Add(ooze.Player2, catalog, "EX1_066");
        Check(ooze.Process(PlayCardTask.Minion(ooze.Player2, body)) && ooze.Player1.Hero.Weapon == null && ooze.Player2.Hero.Weapon != null,
            "Acidic Swamp Ooze destroys only the opposing weapon");

        var demons = Start(catalog, CardClass.WARLOCK);
        foreach (string id in new[] { "EX1_313", "EX1_319", "CS2_181" })
            Check(demons.Process(PlayCardTask.Minion(demons.Player1, Add(demons.Player1, catalog, id))), id + " resolves its Battlecry");
        var blademaster = demons.Player1.BoardZone.Last();
        Check(demons.Player1.Hero.Damage == 8 && demons.Player2.Hero.Damage == 0 && blademaster.Damage == 4,
            "classic Demon Battlecries damage the friendly hero and Injured Blademaster hits itself");
        NextTurn(demons);
        var other = Summon(demons.Player2, catalog, "CS2_182");
        var dread = (Minion)Add(demons.Player1, catalog, "CS2_064");
        Check(demons.Process(PlayCardTask.Minion(demons.Player1, dread)) && dread.Damage == 0 && other.Damage == 1 &&
            blademaster.Damage == 5 && demons.Player1.Hero.Damage == 9 && demons.Player2.Hero.Damage == 1,
            "Dread Infernal hits all other characters once");
        NextTurn(demons);
        Cast(demons, catalog, "EX1_312");
        Check(demons.Player1.BoardZone.Count == 0 && demons.Player2.BoardZone.Count == 0 && demons.Player1.Hero.Damage == 9,
            "Twisting Nether destroys both sides' minions");

        var shock = Start(catalog, CardClass.SHAMAN);
        Cast(shock, catalog, "EX1_238", shock.Player2.Hero);
        Cast(shock, catalog, "EX1_241", shock.Player2.Hero);
        Check(shock.Player2.Hero.Damage == 8 && shock.Player1.OverloadOwed == 3, "Lightning Bolt and Lava Burst apply historical damage and Overload");

        var flare = Start(catalog, CardClass.HUNTER);
        var hiddenFriend = Summon(flare.Player1, catalog, "CS2_059");
        var hiddenEnemy = Summon(flare.Player2, catalog, "CS2_059");
        Cast(flare, catalog, "EX1_289");
        Check(flare.Process(EndTurnTask.Any(flare.Player1)), "pass to the opponent for the enemy secret");
        flare.Player2.BaseMana = 10;
        Check(flare.Process(PlayCardTask.Spell(flare.Player2, Add(flare.Player2, catalog, "EX1_289"))) &&
            flare.Process(EndTurnTask.Any(flare.Player2)), "opponent plays a secret");
        int deck = flare.Player1.DeckZone.Count;
        Cast(flare, catalog, "EX1_544");
        Check(!hiddenFriend.HasStealth && !hiddenEnemy.HasStealth && flare.Player1.SecretZone.Count == 1 && flare.Player2.SecretZone.Count == 0 &&
            flare.Player1.DeckZone.Count == deck - 1, "Flare reveals both sides, removes only enemy secrets and draws");

        var priest = Start(catalog, CardClass.PRIEST);
        var soulpriest = (Minion)Add(priest.Player1, catalog, "EX1_591");
        Check(priest.Process(PlayCardTask.Minion(priest.Player1, soulpriest)), "Soulpriest enters play");
        var victim = Summon(priest.Player2, catalog, "CS2_182");
        UsePower(priest, "CS1h_001", victim);
        Check(victim.Damage == 2, "Soulpriest converts the owner's hero power to damage");
        NextTurn(priest);
        Cast(priest, catalog, "EX1_332", soulpriest);
        UsePower(priest, "CS1h_001", victim);
        Check(victim.Damage == 0, "Silencing Soulpriest restores ordinary healing");
    }

    private static void VerifyClassicDeathrattles(CampaignCardCatalog catalog)
    {
        var thalnos = Start(catalog, CardClass.MAGE);
        Summon(thalnos.Player1, catalog, "EX1_012");
        Cast(thalnos, catalog, "CS2_029", thalnos.Player2.Hero);
        int deck = thalnos.Player1.DeckZone.Count;
        Cast(thalnos, catalog, "EX1_400");
        Check(thalnos.Player2.Hero.Damage == 7 && thalnos.Player1.DeckZone.Count == deck - 1,
            "Thalnos grants one Spell Damage while alive and draws on death");

        var revenge = Start(catalog, CardClass.MAGE);
        var target = Summon(revenge.Player2, catalog, "CS2_182");
        var sylvanas = Summon(revenge.Player1, catalog, "EX1_016");
        Cast(revenge, catalog, "EX1_279", sylvanas);
        Check(target.Controller == revenge.Player1 && target.Zone == revenge.Player1.BoardZone && revenge.Player2.BoardZone.Count == 0,
            "Sylvanas moves a random opposing minion to the freed friendly slot");

        var blast = Start(catalog, CardClass.MAGE);
        var abomination = Summon(blast.Player1, catalog, "EX1_097");
        var ally = Summon(blast.Player1, catalog, "CS2_182");
        var enemy = Summon(blast.Player2, catalog, "CS2_182");
        Cast(blast, catalog, "EX1_279", abomination);
        Check(blast.Player1.Hero.Damage == 2 && blast.Player2.Hero.Damage == 2 && ally.Damage == 2 && enemy.Damage == 2,
            "Abomination damages all characters on both sides by two");

        var ash = Start(catalog, CardClass.PALADIN);
        var tirion = Summon(ash.Player1, catalog, "EX1_383");
        Check(tirion.HasDivineShield && tirion.HasTaunt, "Tirion starts with Divine Shield and Taunt");
        Cast(ash, catalog, "EX1_312");
        Check(ash.Player1.Hero.Weapon is { } sword && sword.Card.Id == "EX1_383t" && sword.AttackDamage == 5 && sword.Durability == 3,
            "Tirion equips the historical 5/3 Ashbringer on death");

        var hunt = Start(catalog, CardClass.HUNTER);
        var left = Summon(hunt.Player1, catalog, "CS2_182");
        var highmane = Summon(hunt.Player1, catalog, "EX1_534");
        var right = Summon(hunt.Player1, catalog, "CS2_182");
        Cast(hunt, catalog, "EX1_279", highmane);
        Check(hunt.Player1.BoardZone.Count == 4 && hunt.Player1.BoardZone[0] == left && hunt.Player1.BoardZone[3] == right &&
            hunt.Player1.BoardZone.Skip(1).Take(2).All(token => token.Card.Id == "EX1_534t" && token.AttackDamage == 2 && token.Health == 2),
            "Highmane summons both 2/2 Hyenas in its former place");

        var beast = Start(catalog, CardClass.MAGE);
        Cast(beast, catalog, "EX1_279", Summon(beast.Player1, catalog, "EX1_577"));
        Check(beast.Player2.BoardZone.Count == 1 && beast.Player2.BoardZone[0] is { } finkle && finkle.Card.Id == "EX1_finkle" &&
            finkle.AttackDamage == 3 && finkle.Health == 3, "The Beast summons 3/3 Finkle for the opponent");
    }

    private static void VerifyClassicAttackSecrets(CampaignCardCatalog catalog)
    {
        var sacrifice = Start(catalog, CardClass.PALADIN);
        var attacker = Summon(sacrifice.Player2, catalog, "CS2_182");
        Arm(sacrifice, catalog, "EX1_130");
        Check(sacrifice.Process(MinionAttackTask.Any(sacrifice.Player2, attacker, sacrifice.Player1.Hero)) &&
            attacker.Damage == 2 && sacrifice.Player1.Hero.Damage == 0 && sacrifice.Player1.SecretZone.Count == 0 &&
            sacrifice.Player1.GraveyardZone.Any(card => card.Card.Id == "EX1_130a"), "Noble Sacrifice intercepts the attack with a 2/1 Defender");

        var reflect = Start(catalog, CardClass.PALADIN);
        attacker = Summon(reflect.Player2, catalog, "CS2_182");
        Arm(reflect, catalog, "EX1_132");
        Check(reflect.Process(MinionAttackTask.Any(reflect.Player2, attacker, reflect.Player1.Hero)) &&
            reflect.Player1.Hero.Damage == 4 && reflect.Player2.Hero.Damage == 4 && reflect.Player1.SecretZone.Count == 0,
            "Eye for an Eye reflects the amount of damage actually taken");

        var revive = Start(catalog, CardClass.PALADIN);
        var allied = Summon(revive.Player1, catalog, "CS2_182");
        Arm(revive, catalog, "EX1_136");
        Check(revive.Process(PlayCardTask.SpellTarget(revive.Player2, Add(revive.Player2, catalog, "EX1_279"), allied)) &&
            revive.Player1.BoardZone.Count == 1 && revive.Player1.BoardZone[0] is { } revived && revived.Id != allied.Id &&
            revived.Card == allied.Card && revived.Health == 1 && revive.Player1.SecretZone.Count == 0, "Redemption revives the dead ally at one Health");

        var immunity = Start(catalog, CardClass.MAGE);
        var protectedHero = immunity.Player1.Hero;
        protectedHero.Damage = 27;
        Arm(immunity, catalog, "EX1_295");
        Check(immunity.Process(PlayCardTask.SpellTarget(immunity.Player2, Add(immunity.Player2, catalog, "CS2_024"), protectedHero)) &&
            protectedHero.Damage == 27 && protectedHero.IsImmune && immunity.Player1.SecretZone.Count == 0,
            "Ice Block prevents lethal damage and grants immunity");
        Check(immunity.Process(PlayCardTask.Spell(immunity.Player2, Add(immunity.Player2, catalog, "CS2_093"))) &&
            protectedHero.Damage == 27 && immunity.Process(EndTurnTask.Any(immunity.Player2)) && !protectedHero.IsImmune,
            "Ice Block prevents further damage in the same turn and expires with that turn");

        var redirect = Start(catalog, CardClass.HUNTER);
        attacker = Summon(redirect.Player2, catalog, "CS2_182");
        Arm(redirect, catalog, "EX1_533");
        Check(redirect.Process(MinionAttackTask.Any(redirect.Player2, attacker, redirect.Player1.Hero)) &&
            redirect.Player1.Hero.Damage == 0 && redirect.Player2.Hero.Damage == 4 && redirect.Player1.SecretZone.Count == 0,
            "Misdirection can force an attacking minion to hit its own hero");

        foreach (int existing in new[] { 1, 6 })
        {
            var snakes = Start(catalog, CardClass.HUNTER);
            var defender = Summon(snakes.Player1, catalog, "CS2_182");
            for (int i = 1; i < existing; i++) Summon(snakes.Player1, catalog, "CS2_182");
            attacker = Summon(snakes.Player2, catalog, "CS2_182");
            Arm(snakes, catalog, "EX1_554");
            Check(snakes.Process(MinionAttackTask.Any(snakes.Player2, attacker, defender)) && snakes.Player1.SecretZone.Count == 0 &&
                snakes.Player1.BoardZone.Count(token => token.Card.Id == "EX1_554t" && token.AttackDamage == 1 && token.Health == 1) == Math.Min(3, 7 - existing),
                "Snake Trap summons up to three Snakes and is consumed even when only one fits");
        }

        var vaporize = Start(catalog, CardClass.MAGE);
        attacker = Summon(vaporize.Player2, catalog, "CS2_182");
        Arm(vaporize, catalog, "EX1_594");
        Check(vaporize.Process(MinionAttackTask.Any(vaporize.Player2, attacker, vaporize.Player1.Hero)) &&
            vaporize.Player1.Hero.Damage == 0 && attacker.Zone.Type == Zone.GRAVEYARD && vaporize.Player1.SecretZone.Count == 0,
            "Vaporize destroys the attacking minion before combat damage");

        var explosion = Start(catalog, CardClass.HUNTER);
        attacker = Summon(explosion.Player2, catalog, "CS2_172");
        var friendly = Summon(explosion.Player1, catalog, "CS2_182");
        Arm(explosion, catalog, "EX1_610");
        Check(explosion.Process(MinionAttackTask.Any(explosion.Player2, attacker, explosion.Player1.Hero)) &&
            attacker.Zone.Type == Zone.GRAVEYARD && explosion.Player2.Hero.Damage == 2 && explosion.Player1.Hero.Damage == 0 &&
            friendly.Damage == 0 && explosion.Player1.SecretZone.Count == 0, "Explosive Trap damages all enemies before the attack resolves");

        var bounce = Start(catalog, CardClass.HUNTER);
        friendly = Summon(bounce.Player1, catalog, "CS2_182");
        attacker = Summon(bounce.Player2, catalog, "CS2_182");
        Arm(bounce, catalog, "EX1_611");
        Check(bounce.Process(MinionAttackTask.Any(bounce.Player2, attacker, friendly)) && friendly.Damage == 0 &&
            attacker.Zone == bounce.Player2.HandZone && attacker.Cost == 6 && bounce.Player1.SecretZone.Count == 0,
            "Freezing Trap returns an attacking enemy minion at two more cost even when it attacks a minion");
    }

    private static void VerifyClassicCardSecrets(CampaignCardCatalog catalog)
    {
        var copy = Start(catalog, CardClass.MAGE);
        Arm(copy, catalog, "EX1_294");
        var played = Add(copy.Player2, catalog, "CS2_151");
        Check(copy.Process(PlayCardTask.Minion(copy.Player2, played)) && copy.Player1.BoardZone.Count == 1 &&
            copy.Player1.BoardZone[0].Card == played.Card && copy.Player2.BoardZone.Count == 2 && copy.Player1.SecretZone.Count == 0,
            "Mirror Entity copies the played minion, without its Battlecry or the summoned token");

        var repent = Start(catalog, CardClass.PALADIN);
        Arm(repent, catalog, "EX1_379");
        var minion = (Minion)Add(repent.Player2, catalog, "CS2_182");
        Check(repent.Process(PlayCardTask.Minion(repent.Player2, minion)) && minion.BaseHealth == 1 && minion.AttackDamage == 4 &&
            repent.Player1.SecretZone.Count == 0, "Repentance sets the played minion's Health to one");

        var snipe = Start(catalog, CardClass.HUNTER);
        Arm(snipe, catalog, "EX1_609");
        minion = (Minion)Add(snipe.Player2, catalog, "CS2_151");
        Check(snipe.Process(PlayCardTask.Minion(snipe.Player2, minion)) && minion.Zone.Type == Zone.GRAVEYARD &&
            snipe.Player2.BoardZone.Count == 1 && snipe.Player2.BoardZone[0].Card.Id == "CS2_152" && snipe.Player1.SecretZone.Count == 0,
            "Snipe deals four after the played minion resolves its Battlecry");

        var bend = Start(catalog, CardClass.MAGE);
        var intended = Summon(bend.Player1, catalog, "CS2_182");
        Arm(bend, catalog, "tt_010");
        var fireball = Add(bend.Player2, catalog, "CS2_029");
        Check(bend.Process(PlayCardTask.SpellTarget(bend.Player2, fireball, intended)) && intended.Damage == 0 &&
            bend.Player1.GraveyardZone.Any(card => card.Card.Id == "tt_010a") && bend.Player1.SecretZone.Count == 0,
            "Spellbender changes the target of an enemy spell from the minion to the 1/3 token");
    }

    private static void VerifyClassicEnchantments(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.SHAMAN);
        var totem = Summon(game.Player1, catalog, "NEW1_009");
        var opposingTotem = Summon(game.Player2, catalog, "NEW1_009");
        var ally = Summon(game.Player1, catalog, "CS2_182");
        Cast(game, catalog, "EX1_244");
        Check(totem.Health == 4 && opposingTotem.Health == 2 && ally.Health == 5,
            "Totemic Might gives two Health only to friendly Totems");
        ally.Damage = 3;
        Cast(game, catalog, "CS2_041", ally);
        Check(ally.Health == 5 && ally.HasTaunt, "Ancestral Healing fully heals the target and grants Taunt");
        Cast(game, catalog, "EX1_245", ally);
        Check(ally.IsSilenced && !ally.HasTaunt && ally.Damage == 1, "Earth Shock silences before dealing its damage");

        var charge = Start(catalog, CardClass.WARRIOR);
        var minion = (Minion)Add(charge.Player1, catalog, "CS2_182");
        Check(charge.Process(PlayCardTask.Minion(charge.Player1, minion)) && minion.IsExhausted, "minion starts exhausted");
        Cast(charge, catalog, "CS2_103", minion);
        Check(minion.HasCharge && !minion.IsExhausted && minion.AttackDamage == 6 &&
            charge.Player1.Options().OfType<MinionAttackTask>().Any(move => move.Source == minion && move.ActionTarget == charge.Player2.Hero),
            "historical Charge gives two Attack and allows attacking the opposing hero");

        var hunt = Start(catalog, CardClass.HUNTER);
        var beast = Summon(hunt.Player1, catalog, "CS2_172");
        var opposingBeast = Summon(hunt.Player2, catalog, "CS2_172");
        var nonBeast = Summon(hunt.Player1, catalog, "CS2_182");
        var trainer = Add(hunt.Player1, catalog, "DS1_070");
        Check(!hunt.Process(PlayCardTask.MinionTarget(hunt.Player1, trainer, opposingBeast)) &&
            !hunt.Process(PlayCardTask.MinionTarget(hunt.Player1, trainer, nonBeast)) &&
            hunt.Process(PlayCardTask.MinionTarget(hunt.Player1, trainer, beast)) && beast.AttackDamage == 5 && beast.Health == 4 && beast.HasTaunt,
            "Houndmaster grants +2/+2 and Taunt to a friendly Beast");
        Cast(hunt, catalog, "EX1_549", opposingBeast);
        Check(opposingBeast.IsImmune && opposingBeast.AttackDamage == 5 && beast.AttackDamage == 5,
            "historical Bestial Wrath can select any Beast and grants two Attack and immunity");
        NextTurn(hunt);
        Check(!opposingBeast.IsImmune && opposingBeast.AttackDamage == 3 && beast.AttackDamage == 5,
            "Bestial Wrath's whole effect expires at turn end");

        foreach (var (id, bonus) in new[] { ("EX1_058", 0), ("EX1_093", 1) })
        {
            var guards = Start(catalog, CardClass.MAGE);
            var far = Summon(guards.Player1, catalog, "CS2_182");
            var left = Summon(guards.Player1, catalog, "CS2_182");
            var right = Summon(guards.Player1, catalog, "CS2_182");
            Check(guards.Process(PlayCardTask.Any(guards.Player1, Add(guards.Player1, catalog, id), zonePosition: 2)) &&
                left.HasTaunt && right.HasTaunt && !far.HasTaunt && left.AttackDamage == 4 + bonus && right.Health == 5 + bonus,
                id + " grants Taunt and the correct bonus to its adjacent pair");
        }

        var murlocs = Start(catalog, CardClass.MAGE);
        var friend = Summon(murlocs.Player1, catalog, "EX1_506a");
        var enemy = Summon(murlocs.Player2, catalog, "EX1_506a");
        var outsider = Summon(murlocs.Player1, catalog, "CS2_182");
        var seer = (Minion)Add(murlocs.Player1, catalog, "EX1_103");
        Check(murlocs.Process(PlayCardTask.Minion(murlocs.Player1, seer)) && friend.Health == 3 && enemy.Health == 3 &&
            seer.Health == 3 && outsider.Health == 5, "classic Coldlight Seer buffs other Murlocs on both sides");

        var rogue = Start(catalog, CardClass.ROGUE);
        var poison = Add(rogue.Player1, catalog, "CS2_074");
        Check(!rogue.Process(PlayCardTask.Spell(rogue.Player1, poison)), "Deadly Poison requires an equipped weapon");
        UsePower(rogue, "CS2_083b");
        Check(rogue.Process(PlayCardTask.Spell(rogue.Player1, poison)) && rogue.Player1.Hero.Weapon.AttackDamage == 3 &&
            rogue.Player1.Hero.Weapon.Durability == 2, "Deadly Poison grants the weapon two Attack");
        Check(rogue.Process(PlayCardTask.Minion(rogue.Player1, Add(rogue.Player1, catalog, "NEW1_024"))) &&
            rogue.Player1.Hero.Weapon.AttackDamage == 4 && rogue.Player1.Hero.Weapon.Durability == 3,
            "Captain Greenskin also increases weapon Durability");

        var gifts = Start(catalog, CardClass.MAGE);
        var mukla = (Minion)Add(gifts.Player1, catalog, "EX1_014");
        Check(gifts.Process(PlayCardTask.Minion(gifts.Player1, mukla)) &&
            gifts.Player2.HandZone.Count(card => card.Card.Id == "EX1_014t") == 2 && !gifts.Player1.HandZone.Any(card => card.Card.Id == "EX1_014t"),
            "King Mukla gives two Bananas to the opponent");
        int baseMana = gifts.Player2.BaseMana;
        var golem = (Minion)Add(gifts.Player1, catalog, "EX1_089");
        Check(gifts.Process(PlayCardTask.Minion(gifts.Player1, golem)) && golem.HasCharge &&
            gifts.Player2.BaseMana == baseMana + 1, "Arcane Golem has Charge and grants a Mana Crystal to the opponent");
        Check(gifts.Process(EndTurnTask.Any(gifts.Player1)), "pass to the owner of the Bananas");
        var banana = gifts.Player2.HandZone.First(card => card.Card.Id == "EX1_014t");
        Check(gifts.Process(PlayCardTask.SpellTarget(gifts.Player2, banana, mukla)) && mukla.AttackDamage == 6 && mukla.Health == 6,
            "the generated Banana grants +1/+1 to the selected minion");
    }

    private static void VerifyClassicReturnAndCombo(CampaignCardCatalog catalog)
    {
        var step = Start(catalog, CardClass.ROGUE);
        var ally = Summon(step.Player1, catalog, "CS2_182");
        var enemy = Summon(step.Player2, catalog, "CS2_182");
        Cast(step, catalog, "EX1_144", ally);
        Check(ally.Zone == step.Player1.HandZone && ally.Cost == 2 && enemy.Zone == step.Player2.BoardZone,
            "Shadowstep returns a friendly minion and discounts it by two");
        var friend = Summon(step.Player1, catalog, "CS2_118");
        Cast(step, catalog, "NEW1_004");
        Check(friend.Zone == step.Player1.HandZone && enemy.Zone == step.Player2.HandZone &&
            step.Player1.BoardZone.Count == 0 && step.Player2.BoardZone.Count == 0, "Vanish returns the minions of both players");

        foreach (bool combo in new[] { false, true })
        {
            var blade = Start(catalog, CardClass.ROGUE);
            if (combo) Cast(blade, catalog, "GAME_005");
            var weapon = Add(blade.Player1, catalog, "EX1_133");
            Check(blade.Process(PlayCardTask.Any(blade.Player1, weapon, blade.Player2.Hero)) && blade.Player1.Hero.Weapon == weapon &&
                blade.Player2.Hero.Damage == (combo ? 2 : 1), "Perdition's Blade selects its Combo damage before equipping");

            var returner = Start(catalog, CardClass.ROGUE);
            var target = Summon(returner.Player2, catalog, "CS2_182");
            if (combo) Cast(returner, catalog, "GAME_005");
            var kidnapper = Add(returner.Player1, catalog, "NEW1_005");
            Check(returner.Process(PlayCardTask.MinionTarget(returner.Player1, kidnapper, combo ? target : null)) &&
                target.Zone.Type == (combo ? Zone.HAND : Zone.PLAY),
                "Kidnapper returns the target only with Combo active");
        }
    }

    private static void VerifyClassicDamagePatterns(CampaignCardCatalog catalog)
    {
        foreach (var (id, damage, overload) in new[] { ("CS2_114", 2, 0), ("DS1_183", 3, 0), ("EX1_251", 2, 2) })
        {
            var game = Start(catalog, CardClass.HUNTER);
            var friend = Summon(game.Player1, catalog, "CS2_182");
            var first = Summon(game.Player2, catalog, "CS2_182");
            var spell = Add(game.Player1, catalog, id);
            Check(!game.Process(PlayCardTask.Spell(game.Player1, spell)), id + " requires two enemy minions in the June build");
            var second = Summon(game.Player2, catalog, "CS2_182");
            Check(game.Process(PlayCardTask.Spell(game.Player1, spell)) && first.Damage == damage && second.Damage == damage &&
                friend.Damage == 0 && game.Player2.Hero.Damage == 0 && game.Player1.OverloadOwed == overload,
                id + " deals damage once to each of two distinct enemy minions and applies the historical Overload");
        }

        var storm = Start(catalog, CardClass.SHAMAN);
        var ally = Summon(storm.Player1, catalog, "CS2_182");
        for (int i = 0; i < 4; i++) Summon(storm.Player2, catalog, "CS2_182");
        Cast(storm, catalog, "EX1_259");
        Check(storm.Player2.BoardZone.All(minion => minion.Damage is 2 or 3) && storm.Player2.Hero.Damage == 0 &&
            ally.Damage == 0 && storm.Player1.OverloadOwed == 2, "Lightning Storm rolls two to three on each enemy minion");

        var swipe = Start(catalog, CardClass.DRUID);
        ally = Summon(swipe.Player1, catalog, "CS2_182");
        var target = Summon(swipe.Player2, catalog, "CS2_182");
        var other = Summon(swipe.Player2, catalog, "CS2_182");
        Cast(swipe, catalog, "CS2_012", target);
        Check(target.Damage == 4 && other.Damage == 1 && swipe.Player2.Hero.Damage == 1 && ally.Damage == 0,
            "Swipe deals four to its one target and one to every other enemy");

        var shot = Start(catalog, CardClass.HUNTER);
        var far = Summon(shot.Player2, catalog, "CS2_182");
        var left = Summon(shot.Player2, catalog, "CS2_182");
        var center = Summon(shot.Player2, catalog, "CS2_182");
        var right = Summon(shot.Player2, catalog, "CS2_182");
        Cast(shot, catalog, "EX1_537", center);
        Check(center.Zone.Type == Zone.GRAVEYARD && left.Damage == 2 && right.Damage == 2 && far.Damage == 0,
            "Explosive Shot damages the targeted minion and its original neighbors");

        var discard = Start(catalog, CardClass.WARLOCK);
        int hand = discard.Player1.HandZone.Count;
        Cast(discard, catalog, "EX1_308", discard.Player2.Hero);
        Check(discard.Player2.Hero.Damage == 4 && discard.Player1.HandZone.Count == hand - 1 && discard.Player1.UsedMana == 0,
            "classic Soulfire deals four, discards once and costs zero");

        var knives = Start(catalog, CardClass.ROGUE);
        ally = Summon(knives.Player1, catalog, "EX1_tk11");
        target = Summon(knives.Player2, catalog, "EX1_tk11");
        int deck = knives.Player1.DeckZone.Count;
        Cast(knives, catalog, "EX1_129");
        Check(target.Damage == 1 && ally.Damage == 0 && knives.Player2.Hero.Damage == 0 && knives.Player1.DeckZone.Count == deck - 1,
            "Fan of Knives hits only enemy minions and draws once");
        Cast(knives, catalog, "EX1_626");
        Check(!target.HasTaunt && target.IsSilenced && ally.HasTaunt && knives.Player1.DeckZone.Count == deck - 2,
            "Mass Dispel silences only enemy minions and draws once");

        var hunts = Start(catalog, CardClass.HUNTER);
        var low = Summon(hunts.Player2, catalog, "EX1_tk11");
        var high = Summon(hunts.Player2, catalog, "CS2_182");
        Check(hunts.Process(PlayCardTask.Minion(hunts.Player1, Add(hunts.Player1, catalog, "NEW1_041"))) &&
            low.Zone.Type == Zone.GRAVEYARD && high.Zone.Type == Zone.PLAY, "Stampeding Kodo destroys an enemy with at most two Attack");
        Cast(hunts, catalog, "EX1_617");
        Check(high.Zone.Type == Zone.GRAVEYARD, "Deadly Shot can destroy an enemy with any Attack");

        var burn = Start(catalog, CardClass.MAGE);
        Summon(burn.Player1, catalog, "EX1_012");
        Check(burn.Process(PlayCardTask.Minion(burn.Player1, Add(burn.Player1, catalog, "EX1_593"))) &&
            burn.Player2.Hero.Damage == 3 && burn.Player1.Hero.Damage == 0, "Nightblade deals three to the opposite hero without Spell Damage");
    }

    private static void VerifyClassicDamageModifiers(CampaignCardCatalog catalog)
    {
        var kill = Start(catalog, CardClass.HUNTER);
        var killCommand = Add(kill.Player1, catalog, "EX1_539");
        Summon(kill.Player2, catalog, "CS2_172");
        Check(PoweredUp.HasCondition(killCommand.Card) && !PoweredUp.IsMet(killCommand),
            "an opposing Beast does not activate the Kill Command highlight");
        var friendlyBeast = Summon(kill.Player1, catalog, "CS2_172");
        Check(PoweredUp.IsMet(killCommand), "a friendly Beast activates the Kill Command highlight");
        kill.Player1.BoardZone.Remove(friendlyBeast);
        Check(!PoweredUp.IsMet(killCommand), "the Kill Command highlight clears when the last friendly Beast leaves");
        kill.Player1.HandZone.Remove(killCommand);
        Cast(kill, catalog, "EX1_539", kill.Player2.Hero);
        Summon(kill.Player1, catalog, "CS2_172");
        Cast(kill, catalog, "EX1_539", kill.Player2.Hero);
        Check(kill.Player2.Hero.Damage == 8, "Kill Command deals three, or five with a friendly Beast");

        var mortal = Start(catalog, CardClass.WARRIOR);
        var mortalStrike = Add(mortal.Player1, catalog, "EX1_408");
        mortal.Player1.Hero.Damage = 17;
        Check(!PoweredUp.IsMet(mortalStrike), "Mortal Strike is not highlighted at thirteen Health");
        mortal.Player1.Hero.Damage = 18;
        Check(PoweredUp.IsMet(mortalStrike), "Mortal Strike is highlighted at twelve Health");
        mortal.Player1.HandZone.Remove(mortalStrike);
        mortal.Player1.Hero.Damage = 17;
        Cast(mortal, catalog, "EX1_408", mortal.Player2.Hero);
        mortal.Player1.Hero.Damage = 18;
        Cast(mortal, catalog, "EX1_408", mortal.Player2.Hero);
        Check(mortal.Player2.Hero.Damage == 10, "Mortal Strike deals four at thirteen Health and six at twelve");

        var bash = Start(catalog, CardClass.WARRIOR);
        var target = Summon(bash.Player2, catalog, "CS2_182");
        bash.Player1.Hero.Armor = 3;
        Cast(bash, catalog, "EX1_410", target);
        Check(target.Damage == 3 && bash.Player1.Hero.Armor == 3, "Shield Slam uses the hero's Armor without spending it");

        var claw = Start(catalog, CardClass.DRUID);
        target = Summon(claw.Player2, catalog, "CS2_182");
        UsePower(claw, "CS2_017");
        Cast(claw, catalog, "CS2_005");
        Cast(claw, catalog, "EX1_578", target);
        Check(target.Damage == 3 && claw.Player1.Hero.AttackDamage == 3, "Savagery uses current hero Attack without attacking");

        var fury = Start(catalog, CardClass.WARRIOR);
        var ally = Summon(fury.Player1, catalog, "CS2_182");
        var rage = Add(fury.Player1, catalog, "CS2_104");
        Check(!fury.Process(PlayCardTask.SpellTarget(fury.Player1, rage, ally)), "Rampage requires an already damaged minion");
        Cast(fury, catalog, "EX1_607", ally);
        Check(ally.Damage == 1 && ally.AttackDamage == 6, "Inner Rage deals one and increases Attack by two");
        Check(fury.Process(PlayCardTask.SpellTarget(fury.Player1, rage, ally)) && ally.Damage == 1 && ally.BaseHealth == 8 && ally.AttackDamage == 9,
            "Rampage buffs a damaged minion by +3/+3");
        Check(fury.Process(PlayCardTask.MinionTarget(fury.Player1, Add(fury.Player1, catalog, "EX1_603"), ally)) &&
            ally.Damage == 2 && ally.AttackDamage == 11, "Cruel Taskmaster deals one and gives two Attack before combat");
    }

    private static void VerifyClassicPassiveCombat(CampaignCardCatalog catalog)
    {
        var battle = Start(catalog, CardClass.MAGE);
        var watcher = Summon(battle.Player1, catalog, "EX1_045");
        var elemental = Summon(battle.Player1, catalog, "CS2_033");
        var target = Summon(battle.Player2, catalog, "CS2_182");
        NextTurn(battle);
        Check(!battle.Player1.Options().OfType<MinionAttackTask>().Any(move => move.Source == watcher),
            "Ancient Watcher cannot attack");
        Check(battle.Process(MinionAttackTask.Any(battle.Player1, elemental, target)) && target.IsFrozen && target.Damage == 3,
            "Water Elemental freezes a character that takes damage in combat");
        var scaled = Summon(battle.Player2, catalog, "NEW1_023");
        var fireball = Add(battle.Player1, catalog, "CS2_029");
        Check(!battle.Process(PlayCardTask.SpellTarget(battle.Player1, fireball, scaled)) &&
            !battle.Player1.Options().OfType<HeroPowerTask>().Any(move => move.ActionTarget == scaled),
            "Faerie Dragon cannot be targeted by spells or hero powers");

        foreach (string id in new[] { "EX1_170", "EX1_522" })
        {
            var poison = Start(catalog, CardClass.MAGE);
            var source = Summon(poison.Player1, catalog, id);
            var victim = Summon(poison.Player2, catalog, "CS2_182");
            NextTurn(poison);
            Check(poison.Process(MinionAttackTask.Any(poison.Player1, source, victim)) && victim.Zone.Type == Zone.GRAVEYARD,
                id + " destroys a damaged minion even when its combat damage is nonlethal");
        }

        foreach (var (id, overload, windfury, taunt) in new[] { ("EX1_243", 2, true, false), ("EX1_250", 3, false, true) })
        {
            var shaman = Start(catalog, CardClass.SHAMAN);
            var minion = (Minion)Add(shaman.Player1, catalog, id);
            Check(shaman.Process(PlayCardTask.Minion(shaman.Player1, minion)) && shaman.Player1.OverloadOwed == overload &&
                minion.HasWindfury == windfury && minion.HasTaunt == taunt, id + " applies its printed keyword and Overload");
        }
    }

    private static void VerifyClassicWeapons(CampaignCardCatalog catalog)
    {
        foreach (var (id, cost, attack, durability, overload, windfury) in new[]
        {
            ("CS2_080", 5, 3, 4, 0, false), ("CS2_091", 1, 1, 4, 0, false), ("CS2_106", 2, 3, 2, 0, false),
            ("CS2_112", 5, 5, 2, 0, false), ("EX1_247", 2, 2, 3, 1, false), ("EX1_567", 5, 2, 8, 2, true)
        })
        {
            var game = Start(catalog, CardClass.WARRIOR);
            var weapon = (Weapon)Add(game.Player1, catalog, id);
            Check(weapon.Cost == cost && game.Process(PlayCardTask.Any(game.Player1, weapon)) && game.Player1.Hero.Weapon == weapon &&
                weapon.AttackDamage == attack && weapon.Durability == durability && game.Player1.OverloadOwed == overload &&
                game.Player1.Hero.HasWindfury == windfury, id + " equips with the June cost, stats and keywords");
        }

        var upgrade = Start(catalog, CardClass.WARRIOR);
        Cast(upgrade, catalog, "EX1_409");
        var axe = upgrade.Player1.Hero.Weapon;
        Check(axe.Card.Id == "EX1_409t" && axe.AttackDamage == 1 && axe.Durability == 3, "Upgrade equips a 1/3 axe when unarmed");
        Cast(upgrade, catalog, "EX1_409");
        Check(upgrade.Player1.Hero.Weapon == axe && axe.AttackDamage == 2 && axe.Durability == 4,
            "Upgrade buffs the existing weapon instead of replacing it");
        Check(upgrade.Process(EndTurnTask.Any(upgrade.Player1)), "pass to the opposing pirate");
        var corsair = Add(upgrade.Player2, catalog, "NEW1_025");
        Check(upgrade.Process(PlayCardTask.Minion(upgrade.Player2, corsair)) && axe.Durability == 3 && axe.AttackDamage == 2,
            "Bloodsail Corsair removes one Durability from the opposing weapon");
    }

    private static void VerifyClassicManaAndHand(CampaignCardCatalog catalog)
    {
        var growth = Start(catalog, CardClass.DRUID);
        growth.Player1.BaseMana = 3;
        Cast(growth, catalog, "CS2_013");
        Check(growth.Player1.BaseMana == 4 && growth.Player1.RemainingMana == 1 &&
            !growth.Player1.HandZone.Any(card => card.Card.Id == "CS2_013t"), "Wild Growth grants an empty Mana Crystal below ten");
        NextTurn(growth);
        growth.Player1.BaseMana = 10;
        Cast(growth, catalog, "CS2_013");
        var excess = growth.Player1.HandZone.Single(card => card.Card.Id == "CS2_013t");
        int deck = growth.Player1.DeckZone.Count;
        Check(excess.Cost == 0 && growth.Process(PlayCardTask.Spell(growth.Player1, excess)) &&
            growth.Player1.BaseMana == 10 && growth.Player1.DeckZone.Count == deck - 1, "Wild Growth at the cap creates the draw spell");

        var warlock = Start(catalog, CardClass.WARLOCK);
        int hand = warlock.Player1.HandZone.Count;
        foreach (var (id, amount) in new[] { ("EX1_306", 1), ("EX1_310", 2) })
        {
            var minion = Add(warlock.Player1, catalog, id);
            Check(warlock.Process(PlayCardTask.Minion(warlock.Player1, minion)) && warlock.Player1.HandZone.Count == hand - amount,
                id + " discards the stated number from its controller's hand");
            hand -= amount;
        }
        NextTurn(warlock);
        var guard = (Minion)Add(warlock.Player1, catalog, "EX1_301");
        Check(warlock.Process(PlayCardTask.Minion(warlock.Player1, guard)) && guard.HasTaunt &&
            warlock.Player1.BaseMana == 9 && warlock.Player2.BaseMana == 1, "Felguard destroys one friendly Mana Crystal");

        var sense = Start(catalog, CardClass.WARLOCK);
        Entity.FromCard(sense.Player1, catalog.FromId("EX1_306"), zone: sense.Player1.DeckZone);
        Entity.FromCard(sense.Player1, catalog.FromId("EX1_310"), zone: sense.Player1.DeckZone);
        Cast(sense, catalog, "EX1_317");
        Check(sense.Player1.HandZone.Any(card => card.Card.Id == "EX1_306") && sense.Player1.HandZone.Any(card => card.Card.Id == "EX1_310"),
            "Sense Demons draws both Demons from the deck");
        Cast(sense, catalog, "EX1_317");
        Check(sense.Player1.HandZone.Count(card => card.Card.Id == "EX1_317t") == 2, "Sense Demons fills missing draws with Imps");

        var priest = Start(catalog, CardClass.PRIEST);
        int opponentHand = priest.Player2.HandZone.Count;
        int opponentDeck = priest.Player2.DeckZone.Count;
        hand = priest.Player1.HandZone.Count;
        Cast(priest, catalog, "CS2_003");
        Cast(priest, catalog, "EX1_339");
        Check(priest.Player2.HandZone.Count == opponentHand && priest.Player2.DeckZone.Count == opponentDeck &&
            priest.Player1.HandZone.Count == hand + 3, "Mind Vision and Thoughtsteal add copies without removing cards from the opponent");
        Cast(priest, catalog, "EX1_345");
        Check(priest.Player2.DeckZone.Count == opponentDeck && priest.Player1.BoardZone.Single().Card.Id == "CS2_182",
            "Mindgames summons a scoped copy from the opponent's deck");
        NextTurn(priest);
        while (!priest.Player2.DeckZone.IsEmpty)
            priest.Player2.SetasideZone.Add(priest.Player2.DeckZone.Remove(0));
        Cast(priest, catalog, "EX1_345");
        Check(priest.Player1.BoardZone.Last() is { } shadow && shadow.Card.Id == "EX1_345t" && shadow.AttackDamage == 0 && shadow.Health == 1,
            "Mindgames summons a 0/1 when the opposing deck has no minions");
    }

    private static void VerifyClassicStatSetting(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.PALADIN);
        var ally = Summon(game.Player1, catalog, "CS2_182");
        var enemy = Summon(game.Player2, catalog, "CS2_182");
        enemy.Damage = 2;
        Cast(game, catalog, "CS2_084", enemy);
        Check(enemy.Health == 1 && enemy.AttackDamage == 4 && ally.Health == 5, "Hunter's Mark sets one minion's Health to 1");
        Cast(game, catalog, "EX1_360", ally);
        Check(ally.AttackDamage == 1 && ally.Health == 5, "Humility sets Attack without changing Health");
        var peace = Add(game.Player1, catalog, "EX1_382");
        Check(!game.Process(PlayCardTask.MinionTarget(game.Player1, peace, ally)) &&
            game.Process(PlayCardTask.MinionTarget(game.Player1, peace, enemy)) && enemy.AttackDamage == 1,
            "Aldor Peacekeeper reduces enemy Attack only");
        Cast(game, catalog, "EX1_619");
        Check(game.Player1.BoardZone.All(minion => minion.Health == 1) && enemy.Health == 1, "Equality affects both boards");
        NextTurn(game);
        Cast(game, catalog, "EX1_407");
        Check(game.Player1.BoardZone.Count + game.Player2.BoardZone.Count == 1, "Brawl leaves one random minion from both boards");

        var dragon = Start(catalog, CardClass.WARRIOR);
        Summon(dragon.Player1, catalog, "CS2_182");
        Summon(dragon.Player2, catalog, "CS2_182");
        var deathwing = Add(dragon.Player1, catalog, "NEW1_030");
        Check(dragon.Process(PlayCardTask.Minion(dragon.Player1, deathwing)) && dragon.Player1.BoardZone.Single() == deathwing &&
            dragon.Player2.BoardZone.Count == 0 && dragon.Player1.HandZone.Count == 0 && dragon.Player2.HandZone.Count > 0,
            "Deathwing destroys every other minion and discards only its owner's hand");
    }

    private static void Arm(Game game, CampaignCardCatalog cards, string id)
    {
        Cast(game, cards, id);
        Check(game.Player1.SecretZone.Count == 1 && game.Process(EndTurnTask.Any(game.Player1)), id + " arms and passes to the opponent");
        game.Player2.BaseMana = 10;
    }

    private static void Choose(Game game, CampaignCardCatalog catalog, string id, int choice, ICharacter target = null)
    {
        var card = Add(game.Player1, catalog, id);
        var move = game.Player1.Options().OfType<PlayCardTask>().OrderByDescending(option => option.ZonePosition).FirstOrDefault(option =>
            option.Source == card && option.ChooseOne == choice && option.ActionTarget == target);
        Check(move != null && game.Process(move), id + " resolves legal choice " + choice);
    }

    private static void Cast(Game game, CampaignCardCatalog catalog, string id, ICharacter target = null)
    {
        var player = game.Player1;
        var spell = Add(player, catalog, id);
        Check(game.Process(PlayCardTask.SpellTarget(player, spell, target)), id + " can be played");
    }

    private static Game Start(CampaignCardCatalog cards, CardClass playerClass, int seed = 17, bool history = true)
    {
        var game = new Game(new GameConfig
        {
            CampaignCards = cards, Player1HeroClass = playerClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 14).ToList(),
            Player2Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 14).ToList(),
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = history, Logging = false
        });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static void UsePower(Game game, string id, ICharacter target = null)
    {
        var player = game.Player1;
        Check(player.Hero.HeroPower.Card.Id == id && player.Hero.HeroPower.Cost == 2, "the class has its historical hero power");
        var move = player.Options().OfType<HeroPowerTask>().First(option => option.ActionTarget == target);
        Check(game.Process(move), "the listed hero power resolves: " + id);
    }

    private static void NextTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.Player1)) && game.Process(EndTurnTask.Any(game.Player2)), "players pass the turn");

    private static IPlayable Add(Controller owner, CampaignCardCatalog cards, string id) =>
        Entity.FromCard(owner, cards.FromId(id), zone: owner.HandZone);

    private static Minion Summon(Controller owner, CampaignCardCatalog cards, string id) =>
        (Minion)Entity.FromCard(owner, cards.FromId(id), zone: owner.BoardZone);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
