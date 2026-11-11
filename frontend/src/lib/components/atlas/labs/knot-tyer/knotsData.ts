import type { Knot } from './types';

export const KNOTS: Knot[] = [
  {
    id: 'figure-eight',
    name: 'Figure-Eight Knot',
    subtitle: 'Stopper knot',
    use: 'Prevents a line from running out through a block or fairlead. The standard stopper knot on every sailboat.',
    avoid: 'Not suitable when you need a loop or when the line must pass through the knot area.',
    tip: 'Form a loop, pass the tail behind the standing part, then back through the loop — the path traces a figure 8.',
    fixture: 'none',
    steps: [
      {
        label: 'Start with a straight line. The working end is on the right.',
        ropePath: 'M 80,200 C 150,200 350,200 420,200'
      },
      {
        label: 'Form a loop by crossing the working end over the standing part.',
        ropePath: 'M 80,200 C 150,200 220,200 250,170 C 280,140 300,140 300,170 C 300,200 280,220 250,230 C 220,240 220,200 300,200 L 420,200'
      },
      {
        label: 'Pass the working end behind the standing part.',
        ropePath: 'M 80,200 C 150,200 210,200 240,170 C 270,140 300,130 300,165 C 300,195 270,210 240,220 C 210,230 200,230 200,200 C 200,170 230,150 260,180 C 290,210 340,200 420,200'
      },
      {
        label: 'Tuck the working end back through the first loop to complete the figure eight.',
        ropePath: 'M 80,200 C 150,200 200,200 230,175 C 260,150 280,140 285,165 C 290,190 270,210 245,218 C 220,226 210,222 215,200 C 220,178 240,160 258,170 C 276,180 280,195 270,205 C 260,215 310,210 420,210'
      }
    ]
  },
  {
    id: 'bowline',
    name: 'Bowline',
    subtitle: 'King of knots',
    use: 'Creates a fixed loop that will not slip or bind under load. Used for attaching sheets to the clew of a sail, mooring lines, and rescue loops.',
    avoid: 'Not reliable in slippery modern line (Dyneema/Spectra) without a stopper. Should not be used for life-critical loads in synthetic rope without backing up.',
    tip: 'Remember: the rabbit comes out of the hole, goes around the tree, and back down the hole.',
    fixture: 'none',
    steps: [
      {
        label: 'Start with a straight line. Working end on the right.',
        ropePath: 'M 80,260 C 150,260 350,260 420,260'
      },
      {
        label: 'Form a small loop (the "rabbit hole") in the standing part.',
        ropePath: 'M 80,260 C 140,260 180,260 210,240 C 240,220 260,210 260,240 C 260,270 230,275 230,260 L 230,250 C 230,250 280,240 350,260 L 420,260'
      },
      {
        label: 'Pass the working end up through the loop — the rabbit comes out of the hole.',
        ropePath: 'M 80,260 C 140,260 180,260 210,240 C 240,220 260,210 260,240 C 260,260 240,270 230,260 L 230,245 C 230,230 250,220 260,200 C 270,180 280,160 290,150 L 300,140'
      },
      {
        label: 'Pass the working end behind the standing part — around the tree.',
        ropePath: 'M 80,260 C 140,260 180,260 210,240 C 240,220 260,210 260,240 C 260,260 240,270 230,260 L 230,245 C 230,225 250,215 265,195 C 275,180 280,165 270,155 C 260,145 240,145 230,155 C 220,165 220,180 230,185'
      },
      {
        label: 'Tuck the end back down through the loop — the rabbit goes back in the hole. Dress the knot snug.',
        ropePath: 'M 80,260 C 140,260 180,260 210,240 C 240,220 258,212 258,235 C 258,255 242,262 235,255 C 228,248 232,232 248,218 C 260,205 268,190 262,175 C 256,160 238,155 228,165 C 218,175 225,195 240,208 C 250,215 248,230 242,240 C 236,250 242,258 250,260'
      }
    ]
  },
  {
    id: 'cleat-hitch',
    name: 'Cleat Hitch',
    subtitle: 'Dock line essential',
    use: 'Securing a dock line, halyard, or sheet to a horn cleat. The single most common knot used when docking.',
    avoid: 'Never add extra locking turns thinking it will be more secure — it makes the line impossible to release under load.',
    tip: 'One full wrap around the base, then alternating figure-eight crosses over the horns, finished with a locking hitch.',
    fixture: 'cleat',
    steps: [
      {
        label: 'Lead the line to the far horn of the cleat.',
        ropePath: 'M 100,320 C 140,320 180,310 220,280 C 240,265 260,250 280,240'
      },
      {
        label: 'Take one full turn around the base of the cleat.',
        ropePath: 'M 100,320 C 140,320 180,310 220,280 C 250,260 290,240 310,240 C 340,240 340,260 310,265 C 280,270 240,265 210,270 C 190,275 185,285 200,290'
      },
      {
        label: 'Cross over the top to the opposite horn in a figure-eight pattern.',
        ropePath: 'M 100,320 C 140,320 180,310 220,280 C 250,260 290,240 310,240 C 340,240 340,260 310,265 C 280,270 250,265 220,270 C 200,275 195,285 215,285 C 240,285 270,265 300,250 C 320,240 330,245 310,260 C 290,275 260,280 240,290'
      },
      {
        label: 'Form the locking hitch — flip a loop under the horn and pull tight.',
        ropePath: 'M 100,320 C 140,320 180,310 220,280 C 250,260 290,240 310,240 C 340,240 340,260 310,265 C 280,270 250,265 220,270 C 200,275 195,285 215,285 C 240,285 270,265 300,250 C 320,240 335,248 315,262 C 295,276 260,280 235,285 C 215,290 210,295 225,298 C 240,301 260,295 270,288'
      }
    ]
  },
  {
    id: 'clove-hitch',
    name: 'Clove Hitch',
    subtitle: 'Quick temporary tie',
    use: 'Quick temporary attachment to a post, piling, or rail. Commonly used for fenders on stanchions and temporary docking.',
    avoid: 'Not reliable for sustained or varying loads — it can work loose or bind so tight it cannot be released. Never use as your primary dock line knot.',
    tip: 'Two identical half-hitches stacked on top of each other. Can be tied in the bight (dropped over a post) for speed.',
    fixture: 'post',
    steps: [
      {
        label: 'Lead the line across the front of the post.',
        ropePath: 'M 100,280 C 150,280 200,275 250,260 C 270,252 280,245 280,240'
      },
      {
        label: 'Wrap around the back of the post and cross over the standing part.',
        ropePath: 'M 100,280 C 150,280 200,275 250,260 C 275,250 295,230 290,215 C 285,200 265,200 250,210 C 235,220 235,235 250,245 C 260,250 270,250 280,240'
      },
      {
        label: 'Take a second turn around the post, above the first.',
        ropePath: 'M 100,280 C 150,280 200,275 250,260 C 275,250 295,230 290,215 C 285,200 265,200 250,210 C 235,220 232,240 248,248 C 262,254 278,248 288,235 C 298,222 295,205 280,195 C 265,185 248,190 240,200'
      },
      {
        label: 'Tuck the working end under the second crossing to lock. Pull both ends to tighten.',
        ropePath: 'M 100,280 C 150,280 200,275 250,260 C 275,250 295,230 290,215 C 285,200 265,200 250,210 C 235,220 232,240 248,248 C 262,254 278,248 288,235 C 298,222 295,205 280,195 C 265,185 248,190 242,202 C 236,214 244,222 256,218'
      }
    ]
  },
  {
    id: 'sheet-bend',
    name: 'Sheet Bend',
    subtitle: 'Joining two lines',
    use: 'Joining two lines of different diameter. Originally used to bend a sheet to the clew of a sail. Essential for extending dock lines or connecting a heaving line to a mooring hawser.',
    avoid: 'Unreliable in very stiff or slippery line. Not secure if the two lines are extremely different in diameter — use a double sheet bend instead.',
    tip: 'The thicker line forms the bight (U-shape), and the thinner line does all the work — up through, around, and tucked under itself.',
    fixture: 'none',
    steps: [
      {
        label: 'Form a bight (U-shape) in the thicker line (shown in darker color).',
        ropePath: 'M 120,260 C 150,260 350,260 400,260',
        ropePathB: 'M 180,310 C 180,310 180,250 220,230 C 260,210 300,230 300,260 C 300,290 300,310 300,310'
      },
      {
        label: 'Pass the working end of the thinner line up through the bight from behind.',
        ropePath: 'M 120,260 C 150,260 210,260 240,250 C 260,244 270,235 260,220 C 250,205 235,210 240,225',
        ropePathB: 'M 180,310 C 180,310 180,250 220,230 C 260,210 300,230 300,260 C 300,290 300,310 300,310'
      },
      {
        label: 'Pass the thin line around behind both legs of the bight.',
        ropePath: 'M 120,260 C 150,260 210,260 240,250 C 260,244 275,235 265,220 C 255,205 230,210 220,225 C 210,240 195,250 180,250 C 165,250 160,240 170,235 C 180,230 200,230 210,235',
        ropePathB: 'M 180,310 C 180,310 180,250 220,230 C 260,210 300,230 300,260 C 300,290 300,310 300,310'
      },
      {
        label: 'Tuck the thin line under itself where it entered the bight. Pull all four ends to tighten.',
        ropePath: 'M 120,260 C 150,260 210,260 240,250 C 260,244 275,235 265,220 C 255,205 230,210 218,228 C 208,242 195,248 182,248 C 168,248 162,240 172,232 C 182,224 202,222 222,228 C 235,232 242,240 238,248',
        ropePathB: 'M 180,310 C 180,310 180,250 220,230 C 260,210 300,230 300,260 C 300,290 300,310 300,310'
      }
    ]
  },
  {
    id: 'round-turn',
    name: 'Round Turn & Two Half Hitches',
    subtitle: 'Ring attachment',
    use: 'Securing a line to a ring, rail, or post when you need to take the strain off the line while finishing the knot. Excellent for mooring to a ring bolt.',
    avoid: 'Not the best choice where rapid release under load is needed. Use a quick-release variant or a cleat hitch instead.',
    tip: 'The round turn (a full 360-degree wrap) absorbs the load, giving you slack to tie the two half hitches comfortably.',
    fixture: 'ring',
    steps: [
      {
        label: 'Lead the line to the ring.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,260 280,250 280,240'
      },
      {
        label: 'Pass through the ring and take a full round turn (360 degrees).',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,250 285,235 C 280,220 265,215 255,225 C 248,232 250,242 258,248'
      },
      {
        label: 'Tie the first half hitch around the standing part.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,250 285,235 C 280,220 265,215 255,225 C 248,232 250,244 260,248 C 268,250 270,258 260,266 C 250,274 230,278 220,274 C 210,270 212,262 222,258'
      },
      {
        label: 'Tie a second half hitch below the first. Pull tight to finish.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,250 285,235 C 280,220 265,215 255,225 C 248,232 250,244 260,248 C 268,250 270,258 260,266 C 250,274 230,278 220,274 C 210,270 212,262 222,258 C 230,255 235,260 230,268 C 225,276 210,282 200,278 C 190,274 192,265 202,260'
      },
      {
        label: 'Dress the knot by sliding both half hitches snug against the round turn.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,250 285,235 C 280,220 265,215 255,225 C 248,232 252,244 262,246 C 270,248 272,256 264,264 C 256,272 238,274 228,270 C 218,266 220,258 230,254 C 238,250 242,256 236,264 C 230,272 214,278 204,274 C 194,270 196,260 208,256'
      }
    ]
  },
  {
    id: 'rolling-hitch',
    name: 'Rolling Hitch',
    subtitle: 'Grip on a loaded line',
    use: 'Gripping a loaded line or spar to take strain in one direction. Used to attach a snubber line to an anchor rode, relieve a riding turn on a winch, or tie to a spar.',
    avoid: 'Only grips in one direction — will slip if pulled the wrong way. Not effective on very slippery modern line without additional friction.',
    tip: 'Two turns on the loaded side, then a half hitch on the other side. The extra turn is always toward the direction of pull.',
    fixture: 'post',
    steps: [
      {
        label: 'Lead the line to the post (or loaded line). The load will be to the left.',
        ropePath: 'M 100,280 C 150,280 200,270 250,255 C 270,248 280,240 280,235'
      },
      {
        label: 'Take the first turn around the post, spiraling upward on the loaded side.',
        ropePath: 'M 100,280 C 150,280 200,270 250,255 C 275,245 295,228 290,212 C 285,198 265,196 250,206 C 238,215 238,230 250,238 C 258,243 268,242 275,235'
      },
      {
        label: 'Take a second turn above the first, also on the loaded side — this creates the grip.',
        ropePath: 'M 100,280 C 150,280 200,270 250,255 C 275,245 295,228 290,212 C 285,198 265,196 250,206 C 238,215 236,232 250,240 C 262,246 278,240 286,226 C 294,212 288,196 272,190 C 258,185 244,192 240,204 C 236,216 244,225 256,224'
      },
      {
        label: 'Cross over the standing part and tie a half hitch on the free side. Pull to lock.',
        ropePath: 'M 100,280 C 150,280 200,270 250,255 C 275,245 295,228 290,212 C 285,198 265,196 250,206 C 238,215 236,232 250,240 C 262,246 278,240 286,226 C 294,212 288,196 272,190 C 258,185 244,192 240,204 C 236,216 245,226 258,222 C 268,218 272,224 264,234 C 256,244 240,248 232,242 C 224,236 228,226 240,222'
      }
    ]
  },
  {
    id: 'anchor-bend',
    name: 'Anchor Bend',
    subtitle: "Fisherman's Bend",
    use: 'Tying an anchor line to the anchor ring. Extremely secure — traditionally the only knot trusted for anchoring. Also used to tie to any ring under heavy load.',
    avoid: 'Can be very difficult to untie after sustained heavy loading. If you expect to untie frequently, consider a shackle instead.',
    tip: 'Like a round turn and two half hitches, but the first half hitch is tucked through the round turn itself, locking it to the ring.',
    fixture: 'ring',
    steps: [
      {
        label: 'Lead the line to the anchor ring.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,260 280,250 280,240'
      },
      {
        label: 'Pass through the ring and take a round turn.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,248 284,234 C 278,220 262,218 256,228'
      },
      {
        label: 'Tie a half hitch, but tuck it through the round turn — this locks the knot to the ring.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,248 284,234 C 278,220 262,218 256,228 C 250,238 258,248 268,246 C 275,244 278,252 270,260 C 262,268 245,272 236,266 C 227,260 230,250 242,248'
      },
      {
        label: 'Tie a second half hitch around the standing part below the first. Seize the tail for permanent anchoring.',
        ropePath: 'M 80,300 C 130,300 200,290 250,270 C 270,258 285,240 278,225 C 270,210 252,210 245,225 C 238,240 248,255 265,258 C 280,260 290,248 284,234 C 278,220 262,218 256,228 C 250,238 258,248 268,246 C 275,244 278,252 270,260 C 262,268 245,272 236,266 C 228,260 232,250 242,246 C 250,242 254,248 248,258 C 242,268 226,274 216,268 C 206,262 210,252 222,248'
      }
    ]
  }
];

export type FixtureType = 'cleat' | 'post' | 'ring' | 'bollard' | 'none';

/** Returns SVG fragment markup for a fixture (cleat, post, ring, bollard). */
export function getFixtureSVG(type: FixtureType): string {
  switch (type) {
    case 'cleat':
      return `
        <g transform="translate(250, 235)">
          <rect x="-50" y="0" width="100" height="14" rx="3" fill="#7a8a9e" stroke="#5a6a7e" stroke-width="1.5"/>
          <rect x="-60" y="-5" width="20" height="24" rx="4" fill="#8a9aae" stroke="#5a6a7e" stroke-width="1.5"/>
          <rect x="40" y="-5" width="20" height="24" rx="4" fill="#8a9aae" stroke="#5a6a7e" stroke-width="1.5"/>
          <rect x="-20" y="5" width="40" height="8" rx="2" fill="#6a7a8e" stroke="#5a6a7e" stroke-width="1"/>
        </g>
      `;
    case 'post':
      return `
        <g transform="translate(268, 160)">
          <rect x="-14" y="0" width="28" height="120" rx="4" fill="#7a8a9e" stroke="#5a6a7e" stroke-width="1.5"/>
          <ellipse cx="0" cy="0" rx="16" ry="5" fill="#8a9aae" stroke="#5a6a7e" stroke-width="1"/>
          <line x1="-10" y1="30" x2="10" y2="30" stroke="#5a6a7e" stroke-width="0.8" opacity="0.5"/>
          <line x1="-10" y1="60" x2="10" y2="60" stroke="#5a6a7e" stroke-width="0.8" opacity="0.5"/>
          <line x1="-10" y1="90" x2="10" y2="90" stroke="#5a6a7e" stroke-width="0.8" opacity="0.5"/>
        </g>
      `;
    case 'ring':
      return `
        <g transform="translate(270, 220)">
          <rect x="-5" y="-30" width="10" height="20" rx="2" fill="#6a7a8e" stroke="#5a6a7e" stroke-width="1.5"/>
          <circle cx="0" cy="5" r="22" fill="none" stroke="#8a9aae" stroke-width="5"/>
          <circle cx="0" cy="5" r="22" fill="none" stroke="#9aaabe" stroke-width="2"/>
        </g>
      `;
    case 'bollard':
      return `
        <g transform="translate(268, 180)">
          <rect x="-18" y="0" width="36" height="80" rx="6" fill="#7a8a9e" stroke="#5a6a7e" stroke-width="1.5"/>
          <ellipse cx="0" cy="0" rx="22" ry="6" fill="#8a9aae" stroke="#5a6a7e" stroke-width="1.5"/>
        </g>
      `;
    default:
      return '';
  }
}
