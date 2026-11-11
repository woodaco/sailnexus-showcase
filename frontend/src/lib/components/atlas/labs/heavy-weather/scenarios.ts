/**
 * Heavy Weather Decision Lab — scenario data.
 */
import type { Scenario } from './types';

export const SCENARIOS: Scenario[] = [
  // Scenario 1: Coastal Blow
  {
    id: 1,
    name: 'Coastal Blow',
    subtitle: 'Moderate Difficulty',
    setting: '30nm offshore, wind building from 20 to 35 knots, 2-3m seas building.',
    showCoastline: false,
    decisions: {
      start: {
        id: 'start',
        situation: 'You are 30nm offshore on a coastal passage. Wind is 20 knots and forecast to build to 35 knots. Seas are 2m and building. Your destination is downwind. A harbor lies 30nm upwind with an exposed bar entrance. What do you do?',
        conditions: { wind: 20, windTrend: 'rising', seas: 2, barometer: 1008, baroTrend: 'falling', time: '10:00', crewStatus: 'Fresh' },
        options: [
          { id: 'a', label: 'Turn Back', icon: 'anchor', brief: 'Head for harbor' },
          { id: 'b', label: 'Continue Reefed', icon: 'sail', brief: 'Reef down, press on' },
          { id: 'c', label: 'Heave To', icon: 'heave', brief: 'Stop and wait it out' }
        ],
        skyDarkness: 0.2, waveAmplitude: 8, rainIntensity: 0.1, boatHeel: 10
      },
      a_harbor: {
        id: 'a_harbor',
        situation: 'You have turned back toward harbor. Wind is now 25 knots on the beam. Seas are building to 2.5m. You can see the harbor entrance ahead, but the bar is exposed to the swell. Breaking waves are visible on the bar. Do you attempt entry or stand off?',
        conditions: { wind: 25, windTrend: 'rising', seas: 2.5, barometer: 1005, baroTrend: 'falling', time: '12:00', crewStatus: 'Tired' },
        options: [
          { id: 'a1', label: 'Enter Harbor', icon: 'anchor', brief: 'Cross the bar now' },
          { id: 'a2', label: 'Stand Off', icon: 'heave', brief: 'Heave-to offshore' }
        ],
        skyDarkness: 0.35, waveAmplitude: 12, rainIntensity: 0.3, boatHeel: 15
      },
      b_continue: {
        id: 'b_continue',
        situation: 'You have reefed down and continued your passage. Wind has built to 35 knots. Seas are now 3m and steep. The boat is handling well under deep reef but the crew is getting tired. Your destination is still 15nm ahead. What is your decision?',
        conditions: { wind: 35, windTrend: 'rising', seas: 3, barometer: 1002, baroTrend: 'falling', time: '14:00', crewStatus: 'Tired' },
        options: [
          { id: 'b1', label: 'Deep Reef, Continue', icon: 'sail', brief: 'Press on to destination' },
          { id: 'b2', label: 'Heave To', icon: 'heave', brief: 'Stop and wait it out' }
        ],
        skyDarkness: 0.5, waveAmplitude: 18, rainIntensity: 0.5, boatHeel: 20
      }
    },
    outcomes: {
      a1_outcome: {
        id: 'a1_outcome', rating: 'poor', stars: 0,
        title: 'Dangerous Bar Crossing',
        explanation: 'Attempting a bar crossing in 30 knots with breaking seas is one of the most dangerous maneuvers in coastal sailing. Many vessels have been lost on harbor bars in exactly these conditions. The boat was knocked sideways by a breaking wave and nearly capsized. You survived, but this was reckless seamanship. The correct action was to stand off until conditions eased.',
        citation: 'As Adlard Coles writes in "Heavy Weather Sailing": "A harbor bar in onshore gales is the most dangerous place a yacht can be... standing off is always preferable to a risky entrance."',
        conditions: { wind: 30, windTrend: 'rising', seas: 3, barometer: 1003, baroTrend: 'falling', time: '12:30', crewStatus: 'Exhausted' },
        skyDarkness: 0.5, waveAmplitude: 20, rainIntensity: 0.5, boatHeel: 30
      },
      a2_outcome: {
        id: 'a2_outcome', rating: 'good', stars: 2,
        title: 'Prudent Standoff',
        explanation: 'Heaving-to offshore and waiting for conditions to moderate was the seamanlike decision. With backed jib, close-hauled main, and helm to lee, the boat drifted slowly to leeward at about 1.5 knots, making a comfortable 60 degrees off the wind. The crew rested, and when the blow eased six hours later, you entered harbor safely.',
        citation: 'Lin and Larry Pardey emphasize in "Storm Tactics Handbook" that heaving-to is the first and most important heavy weather tactic to master: "It gives the crew time to think, rest, and make good decisions."',
        conditions: { wind: 25, windTrend: 'steady', seas: 2.5, barometer: 1005, baroTrend: 'steady', time: '13:00', crewStatus: 'Fresh' },
        skyDarkness: 0.35, waveAmplitude: 12, rainIntensity: 0.2, boatHeel: 8
      },
      b1_outcome: {
        id: 'b1_outcome', rating: 'acceptable', stars: 1,
        title: 'Completed but Costly',
        explanation: 'You reached your destination under deep reef, but the last 15nm were grueling. The crew was exhausted, rigging was stressed, and a spreader boot chafed through. The passage was completed, but at the cost of crew welfare and gear wear. Heaving-to would have been more comfortable and allowed the blow to pass.',
        citation: 'Hal Roth notes in "Handling Storms at Sea": "The urge to press on is strong, but fatigue is the great enemy of good seamanship. A well-rested crew makes better decisions."',
        conditions: { wind: 35, windTrend: 'steady', seas: 3, barometer: 1000, baroTrend: 'falling', time: '18:00', crewStatus: 'Exhausted' },
        skyDarkness: 0.55, waveAmplitude: 18, rainIntensity: 0.4, boatHeel: 22
      },
      b2_outcome: {
        id: 'b2_outcome', rating: 'best', stars: 3,
        title: 'Textbook Heavy Weather Seamanship',
        explanation: 'Heaving-to in 35 knots was the ideal response. The boat lay comfortably with backed jib and reefed main, making about 1.5 knots of leeway. The slick to windward smoothed breaking crests. The crew rested below, ate a hot meal, and when the front passed eight hours later, resumed the passage in moderating conditions. Seamanship at its finest.',
        citation: 'As the Pardeys teach: "Heaving-to creates a slick to windward that calms breaking seas. The boat looks after herself while the crew rests. It is the single most important heavy weather skill."',
        conditions: { wind: 35, windTrend: 'falling', seas: 3, barometer: 1002, baroTrend: 'rising', time: '14:30', crewStatus: 'Fresh' },
        skyDarkness: 0.45, waveAmplitude: 15, rainIntensity: 0.3, boatHeel: 8
      },
      c_outcome: {
        id: 'c_outcome', rating: 'acceptable', stars: 1,
        title: 'Premature but Safe',
        explanation: 'Heaving-to in 20 knots was safe but premature. These were manageable sailing conditions and you had options. By stopping early you lost time unnecessarily. However, you demonstrated good awareness of the tactic. The better choice would have been to continue under reef and heave-to only when conditions worsened beyond comfortable sailing.',
        citation: 'Adlard Coles advises: "The decision to heave-to should be made before conditions force it upon you -- but not so early that progress is abandoned without cause."',
        conditions: { wind: 20, windTrend: 'rising', seas: 2, barometer: 1008, baroTrend: 'falling', time: '10:30', crewStatus: 'Fresh' },
        skyDarkness: 0.2, waveAmplitude: 8, rainIntensity: 0.1, boatHeel: 5
      }
    },
    transitions: {
      a: 'a_harbor', b: 'b_continue', c: 'c_outcome',
      a1: 'a1_outcome', a2: 'a2_outcome',
      b1: 'b1_outcome', b2: 'b2_outcome'
    },
    startNode: 'start'
  },

  // Scenario 2: Mid-Ocean Storm
  {
    id: 2,
    name: 'Mid-Ocean Storm',
    subtitle: 'Hard Difficulty',
    setting: '500nm from nearest land, deepening low approaching. Wind 35kt now, forecast 50kt in 12 hours. 4-6m seas.',
    showCoastline: false,
    decisions: {
      start: {
        id: 'start',
        situation: 'You are 500 nautical miles from the nearest land. The barometer is falling fast -- 5mb in the last 3 hours. Wind is 35 knots now, and the forecast calls for 50 knots within 12 hours. Seas are 4 meters and building. This is a deepening low. What is your strategy?',
        conditions: { wind: 35, windTrend: 'rising', seas: 4, barometer: 998, baroTrend: 'falling', time: '06:00', crewStatus: 'Fresh' },
        options: [
          { id: 'a', label: 'Run Off', icon: 'run', brief: 'Turn downwind and run' },
          { id: 'b', label: 'Heave To', icon: 'heave', brief: 'Back jib, lash helm' },
          { id: 'c', label: 'Deploy Sea Anchor', icon: 'drogue', brief: 'Parachute anchor from bow' },
          { id: 'd', label: 'Lie Ahull', icon: 'ahull', brief: 'Drop all sail, drift' }
        ],
        skyDarkness: 0.5, waveAmplitude: 22, rainIntensity: 0.5, boatHeel: 15
      },
      a_running: {
        id: 'a_running',
        situation: 'You are running downwind. Speed is building dangerously -- 8 knots under bare poles. The stern is lifting on 5-meter swells and the risk of broaching is increasing. Breaking crests are starting to curl over. You need to control your speed. What do you do?',
        conditions: { wind: 45, windTrend: 'rising', seas: 5, barometer: 993, baroTrend: 'falling', time: '12:00', crewStatus: 'Tired' },
        options: [
          { id: 'a1', label: 'Trail Warps', icon: 'drogue', brief: 'Drag lines to slow down' },
          { id: 'a2', label: 'Bare Poles', icon: 'sail', brief: 'Keep running, no warps' }
        ],
        skyDarkness: 0.7, waveAmplitude: 28, rainIntensity: 0.7, boatHeel: 18
      },
      b_hove: {
        id: 'b_hove',
        situation: 'You hove-to and the boat settled comfortably -- for a time. But now at 45 knots, the seas are too steep. The backed jib is flogging violently and a breaking crest has slammed the beam, nearly rolling you. The heave-to position is becoming untenable. What is your next move?',
        conditions: { wind: 45, windTrend: 'rising', seas: 5.5, barometer: 991, baroTrend: 'falling', time: '14:00', crewStatus: 'Tired' },
        options: [
          { id: 'b1', label: 'Switch to Running', icon: 'run', brief: 'Bear off, trail warps' },
          { id: 'b2', label: 'Deploy Sea Anchor', icon: 'drogue', brief: 'Parachute from bow' }
        ],
        skyDarkness: 0.75, waveAmplitude: 30, rainIntensity: 0.75, boatHeel: 25
      }
    },
    outcomes: {
      a1_outcome: {
        id: 'a1_outcome', rating: 'good', stars: 2,
        title: 'Controlled Retreat',
        explanation: 'Trailing warps from the stern was the right call. The looped lines created drag that kept your speed to 4-5 knots, preventing broaching. The stern stayed square to the following seas. You rode out the 50-knot storm running downwind for 18 hours, covering 90nm of sea room. Tiring but effective.',
        citation: 'This is the "Pardey method" -- Lin and Larry Pardey advocate trailing a long bight of line (at least 300 feet) from the stern quarters: "The drag holds the stern to the seas and the boat steers herself."',
        conditions: { wind: 50, windTrend: 'steady', seas: 6, barometer: 988, baroTrend: 'steady', time: '18:00', crewStatus: 'Exhausted' },
        skyDarkness: 0.8, waveAmplitude: 32, rainIntensity: 0.8, boatHeel: 12
      },
      a2_outcome: {
        id: 'a2_outcome', rating: 'acceptable', stars: 1,
        title: 'Too Fast, Too Dangerous',
        explanation: 'Running under bare poles without warps meant your speed kept climbing. At 9 knots in 50 knots of wind, the boat surfed down wave faces and nearly pitchpoled twice. You eventually had to deploy warps anyway after a terrifying broach. The delay in slowing down put the boat and crew at unnecessary risk.',
        citation: 'Hal Roth warns: "A yacht running too fast in a storm is like a car on ice -- by the time you react, it is too late. Warps should be deployed early, before you need them desperately."',
        conditions: { wind: 50, windTrend: 'steady', seas: 6, barometer: 988, baroTrend: 'steady', time: '15:00', crewStatus: 'Exhausted' },
        skyDarkness: 0.8, waveAmplitude: 32, rainIntensity: 0.8, boatHeel: 28
      },
      b1_outcome: {
        id: 'b1_outcome', rating: 'good', stars: 2,
        title: 'Tactical Transition',
        explanation: 'Recognizing that heaving-to was no longer working and switching to running with warps showed good tactical judgment. The transition from beam-to to stern-to was the most dangerous moment, but once warps were streamed and the boat was running steadily, you were secure. Adaptability is key in heavy weather.',
        citation: 'Adlard Coles notes: "There is no single tactic for all conditions. The seamanlike approach is to match the tactic to the sea state, and be prepared to change when conditions demand it."',
        conditions: { wind: 50, windTrend: 'steady', seas: 6, barometer: 989, baroTrend: 'steady', time: '16:00', crewStatus: 'Exhausted' },
        skyDarkness: 0.8, waveAmplitude: 30, rainIntensity: 0.75, boatHeel: 12
      },
      b2_outcome: {
        id: 'b2_outcome', rating: 'best', stars: 3,
        title: 'Optimal Storm Survival',
        explanation: 'Deploying the parachute sea anchor from the bow was the best response. The 12-foot parachute held the bow at 40-50 degrees to the wind and seas. Wave crests passed under the hull rather than breaking against the beam. The crew went below, ate, slept in shifts, and the boat looked after herself for 20 hours until the storm passed. No crew effort required on deck.',
        citation: 'The Pardeys consider the para-anchor the ultimate storm tactic for boats under 45 feet: "Once deployed, the crew is freed from the helm. The boat lies safely with no risk of broach or pitchpole."',
        conditions: { wind: 50, windTrend: 'falling', seas: 6, barometer: 990, baroTrend: 'rising', time: '20:00', crewStatus: 'Fresh' },
        skyDarkness: 0.75, waveAmplitude: 28, rainIntensity: 0.6, boatHeel: 8
      },
      c_outcome: {
        id: 'c_outcome', rating: 'best', stars: 3,
        title: 'Proactive and Prepared',
        explanation: 'Deploying the sea anchor early, before conditions deteriorated to survival level, was masterful seamanship. You set the parachute in 35 knots while it was still manageable on deck, rather than waiting until 50 knots when foredeck work becomes dangerous. The boat lay comfortably bow-to for 24 hours. The crew was well-rested when the storm abated.',
        citation: 'As Hal Roth advises: "The time to set the sea anchor is when you first think about it, not three hours later when the foredeck is awash and the crew can barely stand."',
        conditions: { wind: 50, windTrend: 'falling', seas: 6, barometer: 990, baroTrend: 'rising', time: '06:00', crewStatus: 'Fresh' },
        skyDarkness: 0.7, waveAmplitude: 28, rainIntensity: 0.5, boatHeel: 8
      },
      d_outcome: {
        id: 'd_outcome', rating: 'poor', stars: 0,
        title: 'Near Disaster',
        explanation: 'Lying ahull -- dropping all sail and allowing the boat to drift beam-on -- is extremely dangerous in breaking seas over 4 meters. With no steerage and no sail to steady her, the boat presented her beam to a breaking crest and was knocked down to 120 degrees. The mast touched the water, lockers emptied, and a crewmember was thrown across the cabin. You were lucky to survive without capsize.',
        citation: 'Adlard Coles is unequivocal: "Lying ahull in survival conditions is an invitation to disaster. The beam-on attitude presents the maximum target to breaking seas... the most dangerous posture a yacht can assume in a storm."',
        conditions: { wind: 50, windTrend: 'steady', seas: 6, barometer: 988, baroTrend: 'falling', time: '12:00', crewStatus: 'Exhausted' },
        skyDarkness: 0.85, waveAmplitude: 35, rainIntensity: 0.9, boatHeel: 35
      }
    },
    transitions: {
      a: 'a_running', b: 'b_hove', c: 'c_outcome', d: 'd_outcome',
      a1: 'a1_outcome', a2: 'a2_outcome',
      b1: 'b1_outcome', b2: 'b2_outcome'
    },
    startNode: 'start'
  },

  // Scenario 3: Lee Shore Crisis
  {
    id: 3,
    name: 'Lee Shore Crisis',
    subtitle: 'Critical Difficulty',
    setting: 'Engine failure, onshore gale 40kt, 5nm to rocky coast, nightfall approaching.',
    showCoastline: true,
    decisions: {
      start: {
        id: 'start',
        situation: 'Your engine has failed. Wind is 40 knots from seaward, pushing you toward a rocky lee shore 5nm downwind. You have two hours of daylight left. The coast has no sheltered harbors within reach. Seas are 4 meters. This is every sailor\'s nightmare. What is your action?',
        conditions: { wind: 40, windTrend: 'steady', seas: 4, barometer: 995, baroTrend: 'falling', time: '16:00', crewStatus: 'Fresh', distToShore: 5 },
        options: [
          { id: 'a', label: 'Sail Off', icon: 'sail', brief: 'Beat away from shore' },
          { id: 'b', label: 'Anchor', icon: 'anchor', brief: 'Deploy ground tackle' },
          { id: 'c', label: 'MAYDAY', icon: 'radio', brief: 'Call for rescue' }
        ],
        skyDarkness: 0.6, waveAmplitude: 24, rainIntensity: 0.6, boatHeel: 20
      },
      a_sailing: {
        id: 'a_sailing',
        situation: 'You are attempting to beat off the lee shore. Every tack gains precious sea room -- or loses it if you are overpowered. The wind is 40 knots and gusting 50. What sail plan do you set?',
        conditions: { wind: 40, windTrend: 'steady', seas: 4, barometer: 995, baroTrend: 'falling', time: '16:15', crewStatus: 'Tired', distToShore: 4.5 },
        options: [
          { id: 'a1', label: 'Full Main + Storm Jib', icon: 'sail', brief: 'Maximum power' },
          { id: 'a2', label: 'Deep Reef + Storm Jib', icon: 'sail', brief: 'Controlled power' }
        ],
        skyDarkness: 0.65, waveAmplitude: 26, rainIntensity: 0.65, boatHeel: 25
      },
      b_anchor: {
        id: 'b_anchor',
        situation: 'You are preparing to anchor. The depth sounder shows 18 meters and the bottom appears to be a mix of sand and rock. You have 60 meters of chain and a 35lb CQR, plus a 25lb Danforth as a kedge. How do you set your ground tackle?',
        conditions: { wind: 40, windTrend: 'steady', seas: 4, barometer: 995, baroTrend: 'falling', time: '16:15', crewStatus: 'Tired', distToShore: 4.8 },
        options: [
          { id: 'b1', label: 'Single Anchor', icon: 'anchor', brief: 'All chain, max scope' },
          { id: 'b2', label: 'Two Anchors', icon: 'anchor', brief: 'Bahamian moor for holding' }
        ],
        skyDarkness: 0.65, waveAmplitude: 26, rainIntensity: 0.65, boatHeel: 10
      }
    },
    outcomes: {
      a1_outcome: {
        id: 'a1_outcome', rating: 'poor', stars: 0,
        title: 'Overpowered and Overwhelmed',
        explanation: 'Full main in 40 knots gusting 50 was far too much sail. The boat was overpowered immediately, heeling beyond 40 degrees with the lee rail buried. The helm was uncontrollable. A gust laid the boat flat and the mainsail flogged violently, tearing the leech. Now with damaged sail and no engine, you are worse off than before. Excessive sail area is a common fatal error on a lee shore.',
        citation: 'Adlard Coles warns: "On a lee shore, the temptation to carry too much sail is overwhelming. But an overpowered boat makes more leeway, not less. The deep-reefed boat that can be held on course will claw off; the overpowered boat that is out of control will not."',
        conditions: { wind: 45, windTrend: 'steady', seas: 4.5, barometer: 994, baroTrend: 'falling', time: '16:30', crewStatus: 'Exhausted', distToShore: 3.5 },
        skyDarkness: 0.7, waveAmplitude: 28, rainIntensity: 0.7, boatHeel: 40
      },
      a2_outcome: {
        id: 'a2_outcome', rating: 'good', stars: 2,
        title: 'Clawing Off the Lee Shore',
        explanation: 'Deep-reefed main and storm jib was the correct sail plan. The boat was balanced and could be held close to the wind. Each tack gained 200 meters of sea room. It was brutal, grinding work -- 15 tacks over 3 hours -- but by nightfall you had 8nm of offing. The boat was pointing well and the crew, though exhausted, had saved the vessel through skilled seamanship.',
        citation: 'As Hal Roth writes: "The ability to claw off a lee shore under storm canvas is the ultimate test of a sailing vessel and her crew. It demands a well-tuned rig, a balanced helm, and nerves of steel."',
        conditions: { wind: 40, windTrend: 'steady', seas: 4, barometer: 995, baroTrend: 'steady', time: '19:00', crewStatus: 'Exhausted', distToShore: 8 },
        skyDarkness: 0.75, waveAmplitude: 24, rainIntensity: 0.5, boatHeel: 22
      },
      b1_outcome: {
        id: 'b1_outcome', rating: 'acceptable', stars: 1,
        title: 'Holding -- For Now',
        explanation: 'You deployed all 60 meters of chain at maximum scope (just over 3:1 in 18m depth). The CQR set in the sandy patches and held initially. But the mixed sand-and-rock bottom offered inconsistent holding, and after two hours the anchor dragged 100 meters before resetting. You spent a terrifying night on anchor watch, re-setting twice. You held until dawn when conditions eased, but it was marginal.',
        citation: 'The RYA Heavy Weather Seamanship guide notes: "Anchoring on a lee shore is a tactic of last resort. The scope must be maximum, the anchor proven in the bottom type, and the crew prepared for the anchor to drag."',
        conditions: { wind: 40, windTrend: 'steady', seas: 4, barometer: 995, baroTrend: 'steady', time: '22:00', crewStatus: 'Exhausted', distToShore: 4.5 },
        skyDarkness: 0.85, waveAmplitude: 26, rainIntensity: 0.5, boatHeel: 5
      },
      b2_outcome: {
        id: 'b2_outcome', rating: 'good', stars: 2,
        title: 'Belt and Braces',
        explanation: 'Setting two anchors was the right approach for mixed bottom. The CQR on full chain as the primary and the Danforth on a long nylon rode as kedge provided redundancy. When the primary dragged on a rocky patch, the kedge held. The combination kept you in position through the night. By dawn the wind had eased to 25 knots and you weighed anchor safely.',
        citation: 'Eric Hiscock advises in "Cruising Under Sail": "In a survival anchoring situation, two anchors on separate rodes are always preferable to one. If the bottom is uncertain, deploy everything you have."',
        conditions: { wind: 40, windTrend: 'falling', seas: 3.5, barometer: 997, baroTrend: 'rising', time: '06:00', crewStatus: 'Exhausted', distToShore: 4.7 },
        skyDarkness: 0.8, waveAmplitude: 22, rainIntensity: 0.3, boatHeel: 5
      },
      c_outcome: {
        id: 'c_outcome', rating: 'best', stars: 3,
        title: 'Correct Call for Help',
        explanation: 'With engine failure, a lee shore at 5nm, and nightfall approaching, issuing a MAYDAY was the correct and responsible decision. This is not a sign of failure -- it is recognizing a genuinely life-threatening situation. The coastguard dispatched a lifeboat that arrived in 45 minutes and took you under tow to a safe harbor. The alternative -- attempting to sail off or anchor in deteriorating conditions without an engine -- could easily have resulted in loss of vessel and life.',
        citation: 'The International Maritime Organization\'s SOLAS convention is clear: "A master who is in a position of grave and imminent danger to their vessel has a duty to request assistance." Adlard Coles adds: "The decision to call for help is not weakness. It is the mark of a skipper who places crew safety above pride."',
        conditions: { wind: 40, windTrend: 'steady', seas: 4, barometer: 995, baroTrend: 'falling', time: '16:30', crewStatus: 'Fresh', distToShore: 5 },
        skyDarkness: 0.6, waveAmplitude: 24, rainIntensity: 0.6, boatHeel: 10
      }
    },
    transitions: {
      a: 'a_sailing', b: 'b_anchor', c: 'c_outcome',
      a1: 'a1_outcome', a2: 'a2_outcome',
      b1: 'b1_outcome', b2: 'b2_outcome'
    },
    startNode: 'start'
  }
];
