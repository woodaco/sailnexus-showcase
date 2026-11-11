export type BottomType = 'sand' | 'mud' | 'rock' | 'grass';
export type AnchorType = 'danforth' | 'cqr' | 'bruce' | 'rocna' | 'fortress';
export type RodeType = 'chain' | 'combo';
export type DeployState =
  | 'idle'
  | 'deploying'
  | 'deployed'
  | 'setting'
  | 'set'
  | 'dragging'
  | 'holding'
  | 'failed';

export interface Scenario {
  id: number;
  name: string;
  bottom: BottomType;
  windSpeed: number;
  depth: number;
  description: string;
  minScope: number;
  bestAnchors: AnchorType[];
  acceptableAnchors: AnchorType[];
  chainPreferred: boolean;
}

export interface AnchorInfo {
  id: AnchorType;
  name: string;
  description: string;
  ratings: Record<BottomType, number>;
}
