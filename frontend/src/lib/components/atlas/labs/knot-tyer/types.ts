export interface KnotStep {
  label: string;
  ropePath: string;
  /** Optional second rope (sheet bend bight). */
  ropePathB?: string;
}

export type KnotFixture = 'none' | 'cleat' | 'post' | 'ring' | 'bollard';

export interface Knot {
  id: string;
  name: string;
  subtitle: string;
  use: string;
  avoid: string;
  tip: string;
  fixture: KnotFixture;
  steps: KnotStep[];
}
