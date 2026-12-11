<!--
  Home page header artwork: the DIRACO globe as fine line work, with a gold orbit and a rising line
  for long-term growth. Drawn in code so it stays sharp at every size and needs no photo.
-->
<svg class="hero-art" viewBox="0 0 560 560" fill="none" aria-hidden="true" focusable="false">
  <defs>
    <radialGradient id="ha-glow" cx="50%" cy="45%" r="55%">
      <stop offset="0" stop-color="#6295D1" stop-opacity="0.32" />
      <stop offset="1" stop-color="#6295D1" stop-opacity="0" />
    </radialGradient>
    <linearGradient id="ha-line" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#9EC0E8" stop-opacity="0.75" />
      <stop offset="1" stop-color="#FBDCCC" stop-opacity="0.45" />
    </linearGradient>
    <linearGradient id="ha-gold" x1="0" y1="1" x2="1" y2="0">
      <stop offset="0" stop-color="#B08D57" stop-opacity="0" />
      <stop offset="0.35" stop-color="#C9A86E" />
      <stop offset="1" stop-color="#E6CFA2" />
    </linearGradient>
    <clipPath id="ha-sphere"><circle cx="280" cy="280" r="200" /></clipPath>
  </defs>

  <circle cx="280" cy="280" r="270" fill="url(#ha-glow)" />

  <g stroke="url(#ha-line)" stroke-width="1.1">
    <circle cx="280" cy="280" r="200" />
    <g clip-path="url(#ha-sphere)">
      <!-- Meridians -->
      <ellipse cx="280" cy="280" rx="40" ry="200" />
      <ellipse cx="280" cy="280" rx="95" ry="200" />
      <ellipse cx="280" cy="280" rx="150" ry="200" />
      <line x1="280" y1="80" x2="280" y2="480" />
      <!-- Parallels -->
      <ellipse cx="280" cy="280" rx="200" ry="34" />
      <ellipse cx="280" cy="200" rx="183" ry="30" />
      <ellipse cx="280" cy="360" rx="183" ry="30" />
      <ellipse cx="280" cy="130" rx="122" ry="20" />
      <ellipse cx="280" cy="430" rx="122" ry="20" />
    </g>
  </g>

  <!-- Orbit -->
  <ellipse cx="280" cy="280" rx="262" ry="86" transform="rotate(-18 280 280)" stroke="#B08D57" stroke-opacity="0.55" stroke-width="1.2" />
  <circle cx="481" cy="225" r="5" fill="#E6CFA2" transform="rotate(-18 280 280)" />

  <!-- Rising line: long-term growth -->
  <path d="M96 420 L196 372 L262 392 L352 300 L420 318 L500 214" stroke="url(#ha-gold)" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" />
  <g fill="#E6CFA2">
    <circle cx="196" cy="372" r="3.5" />
    <circle cx="262" cy="392" r="3.5" />
    <circle cx="352" cy="300" r="3.5" />
    <circle cx="420" cy="318" r="3.5" />
    <circle cx="500" cy="214" r="5" />
  </g>
</svg>

<style>
  .hero-art {
    width: 100%;
    height: auto;
    max-width: 34rem;
  }

  @media (prefers-reduced-motion: no-preference) {
    .hero-art {
      animation: art-in 1.1s cubic-bezier(0.2, 0.7, 0.2, 1) both;
    }

    @keyframes art-in {
      from {
        opacity: 0;
        transform: scale(0.96);
      }
    }
  }
</style>
