/**
 * Heavy Weather Decision Lab — types.
 */

export type OutcomeRating = 'best' | 'good' | 'acceptable' | 'poor';

export type WindTrend = 'rising' | 'steady' | 'falling';
export type CrewStatus = 'Fresh' | 'Tired' | 'Exhausted';

export interface Conditions {
  wind: number; // knots
  windTrend: WindTrend;
  seas: number; // meters
  barometer: number; // mb
  baroTrend: WindTrend;
  time: string;
  crewStatus: CrewStatus;
  distToShore?: number; // nm, for lee shore
}

export type DecisionIcon = 'sail' | 'anchor' | 'radio' | 'run' | 'heave' | 'drogue' | 'ahull';

export interface DecisionOption {
  id: string;
  label: string;
  icon: DecisionIcon;
  brief: string;
}

export interface DecisionNode {
  id: string;
  situation: string;
  conditions: Conditions;
  options: DecisionOption[];
  skyDarkness: number;
  waveAmplitude: number;
  rainIntensity: number;
  boatHeel: number;
}

export interface OutcomeNode {
  id: string;
  rating: OutcomeRating;
  stars: number;
  title: string;
  explanation: string;
  citation: string;
  conditions: Conditions;
  skyDarkness: number;
  waveAmplitude: number;
  rainIntensity: number;
  boatHeel: number;
}

export interface Scenario {
  id: number;
  name: string;
  subtitle: string;
  setting: string;
  showCoastline: boolean;
  decisions: Record<string, DecisionNode>;
  outcomes: Record<string, OutcomeNode>;
  /** Maps decision option id -> next decision id or outcome id */
  transitions: Record<string, string>;
  startNode: string;
}

export const SVG_W = 600;
export const SVG_H = 350;
