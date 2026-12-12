import { keyframes } from '@emotion/react';
import Box from '@mui/material/Box';
import type { SxProps, Theme } from '@mui/material/styles';

// A loop that shows the three steps: create a board, share the link, draw together.
// Without motion the picture shows the finished board, so every element is drawn in
// its final state and the keyframes only hide or move it earlier in the loop.
export const LOOP_SECONDS = 14;

// "linear" keeps a cursor at the end of the line it draws until the next point
type Point = [percent: number, x: number, y: number, pace?: 'linear'];

const colors = { anna: '#6965db', ben: '#e8590c', cleo: '#2b8a3e' };

// visible between two moments of the loop
function showBetween(from: number, to: number) {
  return keyframes({
    [`0%, ${from}%`]: { opacity: 0 },
    [`${from + 2}%, ${to}%`]: { opacity: 1 },
    [`${to + 2}%, 100%`]: { opacity: 0 },
  });
}

function drawBetween(from: number, to: number) {
  return keyframes({
    [`0%, ${from}%`]: { strokeDashoffset: 1, opacity: 1, animationTimingFunction: 'linear' },
    [`${to}%, 95%`]: { strokeDashoffset: 0, opacity: 1 },
    '98%, 100%': { strokeDashoffset: 0, opacity: 0 },
  });
}

function moveAlong(points: Point[]) {
  return keyframes(
    Object.fromEntries(
      points.map(([percent, x, y, pace = 'ease-in-out']) => [
        `${percent}%`,
        { transform: `translate(${x}px, ${y}px)`, animationTimingFunction: pace },
      ]),
    ),
  );
}

function ellipsePoints(from: number, to: number): Point[] {
  return Array.from({ length: 13 }, (_, step) => {
    const angle = -Math.PI / 2 + (step / 12) * 2 * Math.PI;

    return [
      from + ((to - from) * step) / 12,
      378 + 62 * Math.cos(angle),
      178 + 42 * Math.sin(angle),
      'linear',
    ];
  });
}

function animate(animation: ReturnType<typeof keyframes>): SxProps<Theme> {
  return {
    '@media (prefers-reduced-motion: no-preference)': {
      animation: `${animation} ${LOOP_SECONDS}s infinite both`,
    },
  };
}

const hiddenWithoutMotion = { '@media (prefers-reduced-motion: reduce)': { display: 'none' } };

const boardAppears = animate(showBetween(13, 95));

const annaMoves = moveAlong([
  [0, 420, 300],
  [8, 268, 196],
  [10, 268, 196],
  [20, 268, 196],
  [26, 356, 52],
  [34, 356, 52],
  [42, 84, 138, 'linear'],
  [46.2, 206, 136, 'linear'],
  [49, 208, 216, 'linear'],
  [53.2, 86, 218, 'linear'],
  [56, 84, 138],
  [61, 214, 178, 'linear'],
  [67, 308, 178],
  [74, 112, 246],
  [100, 112, 246],
]);

const benMoves = moveAlong([
  [0, 540, 120],
  [40, 540, 120],
  ...ellipsePoints(46, 58),
  [66, 446, 250],
  [100, 446, 250],
]);

const cleoMoves = moveAlong([
  [0, 250, 400],
  [56, 250, 400],
  [66, 166, 296, 'linear'],
  [78, 358, 296],
  [84, 380, 318],
  [100, 380, 318],
]);

interface CursorProps {
  name: string;
  color: string;
  from: number;
  movement: ReturnType<typeof keyframes>;
  restingPlace: string;
}

function Cursor({ name, color, from, movement, restingPlace }: CursorProps) {
  return (
    <Box component="g" sx={animate(showBetween(from, 95))}>
      <Box component="g" sx={{ transform: restingPlace, ...animate(movement) }}>
        <path d="M0 0l5 16 3.5-6.5L15 6z" fill={color} stroke="#fff" strokeWidth="1.2" />
        <rect x="12" y="15" width={name.length * 7 + 14} height="18" rx="6" fill={color} />
        <text x="19" y="28" fill="#fff" fontSize="11" fontWeight="600">
          {name}
        </text>
      </Box>
    </Box>
  );
}

export function BoardAnimation() {
  return (
    <Box
      component="svg"
      viewBox="0 0 520 380"
      role="img"
      aria-label="A board is created, its link is copied, and three people draw on it together."
      sx={{
        display: 'block',
        width: '100%',
        height: 'auto',
        userSelect: 'none',
        '& text': { fontFamily: 'inherit' },
        '& .paper': { fill: 'var(--mui-palette-background-paper)' },
        '& .line': { stroke: 'var(--mui-palette-divider)' },
        '& .ink': { fill: 'var(--mui-palette-text-primary)' },
        '& .soft': { fill: 'var(--mui-palette-divider)' },
      }}
    >
      <rect className="paper line" x="10" y="10" width="500" height="360" rx="18" />

      {/* 1. Create */}
      <Box component="g" sx={{ ...hiddenWithoutMotion, ...animate(showBetween(-2, 11)) }}>
        <rect x="186" y="168" width="148" height="44" rx="10" fill={colors.anna} />
        <text x="260" y="195" textAnchor="middle" fill="#fff" fontSize="15" fontWeight="600">
          + Create board
        </text>
      </Box>

      <Box component="g" sx={boardAppears}>
        <rect className="paper line" x="28" y="28" width="104" height="30" rx="8" />
        <rect className="soft" x="38" y="37" width="12" height="12" rx="3" />
        <circle className="soft" cx="66" cy="43" r="6" />
        <path className="soft" d="M88 36l7 13H81z" />
        <rect className="soft" x="106" y="41" width="16" height="4" rx="2" />
      </Box>

      {/* 2. Share */}
      <Box component="g" sx={{ ...hiddenWithoutMotion, ...animate(showBetween(19, 39)) }}>
        <rect className="paper line" x="152" y="28" width="232" height="36" rx="10" />
        <text className="ink" x="166" y="51" fontSize="12" opacity="0.75">
          inkbar/board/7f3a...
        </text>
        <rect x="312" y="34" width="66" height="24" rx="7" fill={colors.anna} />
        <text x="345" y="50" textAnchor="middle" fill="#fff" fontSize="11" fontWeight="600">
          Copy
        </text>
        <Box component="g" sx={animate(showBetween(27, 41))}>
          <rect x="312" y="34" width="66" height="24" rx="7" fill={colors.cleo} />
          <text x="345" y="50" textAnchor="middle" fill="#fff" fontSize="11" fontWeight="600">
            Copied
          </text>
        </Box>
      </Box>

      {[
        { initial: 'A', color: colors.anna, x: 428, from: 15 },
        { initial: 'B', color: colors.ben, x: 452, from: 40 },
        { initial: 'C', color: colors.cleo, x: 476, from: 56 },
      ].map(({ initial, color, x, from }) => (
        <Box key={initial} component="g" sx={animate(showBetween(from, 95))}>
          <circle cx={x} cy="44" r="13" fill={color} stroke="#fff" strokeWidth="2" />
          <text x={x} y="48" textAnchor="middle" fill="#fff" fontSize="11" fontWeight="700">
            {initial}
          </text>
        </Box>
      ))}

      {/* 3. Draw together */}
      <g fill="none" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round">
        {[
          {
            d: 'M84 138C124 135 168 139 206 136C210 160 207 190 208 216C168 220 124 215 86 218C82 190 86 162 84 138',
            color: colors.anna,
            from: 42,
            to: 56,
          },
          {
            d: 'M378 136C414 135 441 154 440 178C440 203 413 221 378 220C343 220 316 202 316 178C317 154 344 135 379 137',
            color: colors.ben,
            from: 46,
            to: 58,
          },
          { d: 'M214 178C244 170 278 186 308 178', color: colors.anna, from: 61, to: 67 },
          { d: 'M296 169L309 178L297 187', color: colors.anna, from: 67, to: 69 },
          {
            d: 'M166 296C200 288 232 303 264 295C298 288 326 302 358 296',
            color: colors.cleo,
            from: 66,
            to: 78,
          },
        ].map(({ d, color, from, to }) => (
          <Box
            key={d}
            component="path"
            d={d}
            pathLength={1}
            stroke={color}
            sx={{ strokeDasharray: '1 1.1', ...animate(drawBetween(from, to)) }}
          />
        ))}
      </g>
      <g className="ink" fontSize="17" fontWeight="600" textAnchor="middle">
        <Box component="text" x="146" y="183" sx={animate(showBetween(56, 95))}>
          Idea
        </Box>
        <Box component="text" x="378" y="184" sx={animate(showBetween(59, 95))}>
          Plan
        </Box>
        <Box component="text" x="262" y="284" sx={animate(showBetween(76, 95))}>
          Let's build it
        </Box>
      </g>

      <Cursor
        name="Ben"
        color={colors.ben}
        from={40}
        movement={benMoves}
        restingPlace="translate(446px, 250px)"
      />
      <Cursor
        name="Cleo"
        color={colors.cleo}
        from={56}
        movement={cleoMoves}
        restingPlace="translate(380px, 318px)"
      />
      <Cursor
        name="Anna"
        color={colors.anna}
        from={-2}
        movement={annaMoves}
        restingPlace="translate(112px, 246px)"
      />
    </Box>
  );
}
