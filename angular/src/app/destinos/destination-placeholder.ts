const DESTINATION_PLACEHOLDER_SVG = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 800 450" role="img" aria-label="Destination placeholder">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#e9eef5"/>
      <stop offset="100%" stop-color="#d5dee9"/>
    </linearGradient>
  </defs>
  <rect width="800" height="450" fill="url(#bg)"/>
  <circle cx="590" cy="125" r="38" fill="#f8fafc" opacity="0.9"/>
  <path d="M0 340 L185 195 L325 305 L485 165 L670 315 L800 230 L800 450 L0 450 Z" fill="#b8c7d9"/>
  <path d="M0 375 L235 235 L395 340 L565 225 L800 355 L800 450 L0 450 Z" fill="#9fb2c9"/>
  <g transform="translate(400 185)" fill="none" stroke="#64748b" stroke-width="6" stroke-linecap="round" stroke-linejoin="round">
    <path d="M0 44 C-22 20 -30 6 -30 -8 A30 30 0 1 1 30 -8 C30 6 22 20 0 44 Z" fill="#f8fafc"/>
    <circle cx="0" cy="-8" r="10" fill="#64748b" stroke="none"/>
  </g>
</svg>`;

export const DESTINATION_PLACEHOLDER_IMAGE = `data:image/svg+xml;charset=UTF-8,${encodeURIComponent(DESTINATION_PLACEHOLDER_SVG)}`;
