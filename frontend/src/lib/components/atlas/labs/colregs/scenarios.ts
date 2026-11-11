/** COLREGS Scenario Lab — 12 vessel encounter scenarios. */
import type { Scenario } from './types';

export const SCENARIOS: Scenario[] = [
	{
		id: 1,
		title: 'Head-On Situation',
		rule: 'Rule 14',
		ruleNumber: '14',
		description:
			'You are in a power-driven vessel on course 000°. Another power-driven vessel is approaching from directly ahead on a reciprocal course 180°.',
		ruleText:
			'When two power-driven vessels are meeting on reciprocal or nearly reciprocal courses so as to involve risk of collision each shall alter her course to starboard so that each shall pass on the port side of the other.',
		vesselA: { type: 'power', x: 300, y: 80, heading: 180, label: 'Vessel A', isUser: false },
		vesselB: { type: 'power', x: 300, y: 320, heading: 0, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on (maintain course and speed)',
			'Give way — alter to starboard',
			'Give way — alter to port',
			'Both alter course to starboard'
		],
		correctIndex: 3,
		explanation:
			'In a head-on situation, BOTH vessels must alter course to starboard so each passes on the port side of the other. Neither vessel is the stand-on vessel.'
	},
	{
		id: 2,
		title: 'Crossing from Starboard',
		rule: 'Rule 15',
		ruleNumber: '15',
		description:
			'You are power-driven on course 000°. A power-driven vessel is crossing from your starboard side on course 270°. Risk of collision exists.',
		ruleText:
			'When two power-driven vessels are crossing so as to involve risk of collision, the vessel which has the other on her own starboard side shall keep out of the way and shall, if the circumstances of the case admit, avoid crossing ahead of the other vessel.',
		vesselA: { type: 'power', x: 500, y: 200, heading: 270, label: 'Vessel A', isUser: false },
		vesselB: { type: 'power', x: 300, y: 320, heading: 0, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on (maintain course and speed)',
			'Give way — alter to starboard, pass astern',
			'Give way — alter to port',
			'Both alter course to starboard'
		],
		correctIndex: 1,
		explanation:
			'You have Vessel A on your starboard side, making you the give-way vessel. You must keep out of the way and avoid crossing ahead — alter to starboard to pass astern.'
	},
	{
		id: 3,
		title: 'Crossing from Port',
		rule: 'Rule 15',
		ruleNumber: '15',
		description:
			'You are power-driven on course 000°. A power-driven vessel is crossing from your port side on course 090°. Risk of collision exists.',
		ruleText:
			'When two power-driven vessels are crossing so as to involve risk of collision, the vessel which has the other on her own starboard side shall keep out of the way and shall, if the circumstances of the case admit, avoid crossing ahead of the other vessel.',
		vesselA: { type: 'power', x: 100, y: 200, heading: 90, label: 'Vessel A', isUser: false },
		vesselB: { type: 'power', x: 300, y: 320, heading: 0, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on (maintain course and speed)',
			'Give way — alter to starboard',
			'Give way — alter to port',
			'Both alter course to starboard'
		],
		correctIndex: 0,
		explanation:
			'Vessel A has you on her starboard side, so she is the give-way vessel. You are the stand-on vessel and must maintain your course and speed.'
	},
	{
		id: 4,
		title: 'Overtaking Situation',
		rule: 'Rule 13',
		ruleNumber: '13',
		description:
			'You are power-driven, approaching another vessel from abaft her beam (coming up from behind at 22.5° abaft her beam). You are the faster vessel.',
		ruleText:
			'Notwithstanding anything contained in the Rules of Part B, Sections I and II, any vessel overtaking any other shall keep out of the way of the vessel being overtaken.',
		vesselA: { type: 'power', x: 300, y: 160, heading: 0, label: 'Vessel A', isUser: false },
		vesselB: { type: 'power', x: 330, y: 320, heading: 350, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on — you are the larger vessel',
			'Give way — keep clear of the overtaken vessel',
			'Sound five short blasts',
			'Both alter course to starboard'
		],
		correctIndex: 1,
		explanation:
			'An overtaking vessel must keep out of the way of the vessel being overtaken, regardless of vessel type. This obligation continues until the overtaking vessel is finally past and clear.'
	},
	{
		id: 5,
		title: 'Sail vs Power',
		rule: 'Rule 18',
		ruleNumber: '18',
		description:
			'You are power-driven on course 045°. A sailing vessel (under sail alone, no engine) is crossing from your starboard side.',
		ruleText: 'A power-driven vessel underway shall keep out of the way of a sailing vessel.',
		vesselA: { type: 'sail', x: 480, y: 150, heading: 225, label: 'Sail Vessel', isUser: false },
		vesselB: { type: 'power', x: 200, y: 320, heading: 45, label: 'You (Power)', isUser: true },
		showWind: true,
		windAngle: 315,
		options: [
			'Stand on — you have right of way as the larger vessel',
			'Give way — power gives way to sail',
			'Sound one short blast and alter to starboard',
			'Both vessels alter course'
		],
		correctIndex: 1,
		explanation:
			'Under Rule 18, a power-driven vessel must keep out of the way of a sailing vessel. The vessel hierarchy places sailing vessels above power-driven vessels.'
	},
	{
		id: 6,
		title: 'Sail vs Sail — Windward Vessel',
		rule: 'Rule 12(a)(ii)',
		ruleNumber: '12',
		description:
			'Two sailing vessels on the same tack (both on starboard tack). You are the windward vessel. Wind is from the north.',
		ruleText:
			'When two sailing vessels are on the same tack, the vessel which is to windward shall keep out of the way of the vessel which is to leeward.',
		vesselA: { type: 'sail', x: 220, y: 200, heading: 135, label: 'Leeward', isUser: false },
		vesselB: { type: 'sail', x: 380, y: 200, heading: 135, label: 'You (Windward)', isUser: true },
		showWind: true,
		windAngle: 180,
		options: [
			'Stand on — windward has right of way',
			'Give way — windward vessel keeps clear',
			'Both alter to starboard',
			'Luff up into the wind'
		],
		correctIndex: 1,
		explanation:
			'When two sailing vessels are on the same tack, the windward vessel must keep out of the way of the leeward vessel. You are windward, so you give way.'
	},
	{
		id: 7,
		title: 'Sail vs Sail — Port Tack Gives Way',
		rule: 'Rule 12(a)(i)',
		ruleNumber: '12',
		description:
			'You are sailing on port tack. Another sailing vessel is approaching on starboard tack. Risk of collision exists.',
		ruleText:
			'When two sailing vessels are approaching one another, so as to involve risk of collision, one of them shall keep out of the way of the other as follows: when each has the wind on a different side, the vessel which has the wind on the port side shall keep out of the way of the other.',
		vesselA: { type: 'sail', x: 430, y: 150, heading: 225, label: 'Starboard Tack', isUser: false },
		vesselB: { type: 'sail', x: 180, y: 300, heading: 45, label: 'You (Port Tack)', isUser: true },
		showWind: true,
		windAngle: 0,
		options: [
			'Stand on — port tack has priority',
			'Give way — port tack keeps clear of starboard tack',
			'Both tack away',
			'Hail the other vessel for instructions'
		],
		correctIndex: 1,
		explanation:
			'The vessel on port tack must keep out of the way of the vessel on starboard tack. "If in doubt, starboard tack has the right of way" is the fundamental sailing right-of-way rule.'
	},
	{
		id: 8,
		title: 'Restricted Visibility',
		rule: 'Rule 19',
		ruleNumber: '19',
		description:
			'Dense fog. Visibility is severely restricted. You detect a vessel on radar, bearing fine on the port bow, appearing to approach.',
		ruleText:
			'Every vessel which is directed to keep out of the way of another vessel shall, so far as possible, take early and substantial action to keep well clear. In restricted visibility, there is no stand-on vessel.',
		vesselA: { type: 'power', x: 200, y: 130, heading: 150, label: 'Radar Contact', isUser: false },
		vesselB: { type: 'power', x: 300, y: 320, heading: 0, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on — vessel is on your port side',
			'Alter to port toward the contact',
			'Take avoiding action — no stand-on vessel in fog',
			'Stop engines and wait'
		],
		correctIndex: 2,
		explanation:
			'In restricted visibility, Rule 19 applies instead of Rules 12–18. There is no stand-on vessel. Every vessel must take avoiding action in ample time. Avoid altering to port for a vessel forward of the beam.'
	},
	{
		id: 9,
		title: 'Vessel Restricted in Ability to Maneuver',
		rule: 'Rule 18',
		ruleNumber: '18',
		description:
			'You are power-driven. Ahead you see a vessel displaying ball-diamond-ball day shapes — she is a dredger restricted in her ability to maneuver (RAM).',
		ruleText:
			'A power-driven vessel underway shall keep out of the way of a vessel restricted in her ability to maneuver.',
		vesselA: { type: 'ram', x: 300, y: 140, heading: 90, label: 'RAM Vessel', isUser: false },
		vesselB: { type: 'power', x: 300, y: 320, heading: 0, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on — you are on her starboard side',
			'Sound five short blasts as a warning',
			'Give way — keep clear of RAM vessel',
			'Overtake on either side'
		],
		correctIndex: 2,
		explanation:
			'Under Rule 18, a power-driven vessel must keep out of the way of a vessel restricted in her ability to maneuver. The RAM vessel is higher in the hierarchy of responsibilities.'
	},
	{
		id: 10,
		title: 'Fishing Vessel Engaged in Fishing',
		rule: 'Rule 18',
		ruleNumber: '18',
		description:
			'You are power-driven. You encounter a trawler with gear deployed, displaying two cone shapes (point to point). She is actively fishing.',
		ruleText:
			'A power-driven vessel underway shall keep out of the way of a vessel engaged in fishing.',
		vesselA: { type: 'fishing', x: 350, y: 180, heading: 90, label: 'Fishing Vessel', isUser: false },
		vesselB: { type: 'power', x: 250, y: 320, heading: 10, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Stand on — crossing rules apply',
			'Give way — keep clear of vessel engaged in fishing',
			'Pass close astern of the trawler',
			'Sound one prolonged blast'
		],
		correctIndex: 1,
		explanation:
			'A vessel engaged in fishing (with gear deployed) is higher in the hierarchy than a power-driven vessel. You must keep clear. Note: a fishing vessel not actively fishing is treated as a power-driven vessel.'
	},
	{
		id: 11,
		title: 'Vessel Not Under Command',
		rule: 'Rule 18',
		ruleNumber: '18',
		description:
			'You are under sail. Ahead you see a vessel displaying two red lights in a vertical line (or two balls by day) — she is not under command (NUC), unable to maneuver.',
		ruleText: 'A sailing vessel underway shall keep out of the way of a vessel not under command.',
		vesselA: { type: 'nuc', x: 300, y: 130, heading: 90, label: 'NUC Vessel', isUser: false },
		vesselB: { type: 'sail', x: 300, y: 320, heading: 0, label: 'You (Sail)', isUser: true },
		showWind: true,
		windAngle: 270,
		options: [
			'Stand on — sail has right of way over power',
			'Give way — keep clear of NUC vessel',
			'Maintain course — she must avoid you',
			'Both vessels stop'
		],
		correctIndex: 1,
		explanation:
			'A vessel not under command is at the top of the hierarchy. ALL other vessels, including sailing vessels, must keep clear of a NUC vessel. She cannot maneuver to avoid you.'
	},
	{
		id: 12,
		title: 'Narrow Channel',
		rule: 'Rule 9',
		ruleNumber: '9',
		description:
			'You are transiting a narrow channel. The channel is clearly defined with buoys on both sides.',
		ruleText:
			'A vessel proceeding along the course of a narrow channel or fairway shall keep as near to the outer limit of the channel or fairway which lies on her starboard side as is safe and practicable.',
		vesselA: { type: 'power', x: 350, y: 140, heading: 180, label: 'Oncoming', isUser: false },
		vesselB: { type: 'power', x: 270, y: 320, heading: 0, label: 'You', isUser: true },
		showWind: false,
		options: [
			'Navigate down the center of the channel',
			'Keep to the starboard side of the channel',
			'Keep to the port side of the channel',
			'The larger vessel chooses the side'
		],
		correctIndex: 1,
		explanation:
			'In a narrow channel, all vessels must keep to the starboard side. This ensures vessels pass port-to-port, just like road traffic in many countries.'
	}
];

export const TOTAL_SCENARIOS = SCENARIOS.length;
