(() => {
  "use strict";

  const canvas = document.getElementById("felt");
  const context = canvas?.getContext("2d", { alpha: false });
  if (!context) return;

  canvas.style.imageRendering = "pixelated";
  const motion = window.matchMedia("(prefers-reduced-motion: reduce)");
  const inks = [
    [15, 39, 39],
    [16, 43, 43],
    [17, 48, 46],
    [19, 54, 50],
    [22, 60, 54],
    [25, 65, 58],
    [27, 69, 61],
    [30, 74, 66],
    [32, 77, 67],
    [27, 69, 62],
    [22, 59, 54],
    [18, 49, 48],
  ];
  const threshold = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
  let coordinates;
  let shades;
  let output;
  let timer;
  let phase = 0;

  function vortex(x, y, centerX, centerY, strength, falloff) {
    const dx = x - centerX;
    const dy = y - centerY;
    const rotation = strength * Math.exp(-(dx * dx + dy * dy) * falloff);
    const cosine = Math.cos(rotation);
    const sine = Math.sin(rotation);
    return [
      centerX + dx * cosine - dy * sine,
      centerY + dx * sine + dy * cosine,
    ];
  }

  // These coordinates describe the marbling. Only the ink running along it moves.
  function resize() {
    const bounds = canvas.getBoundingClientRect();
    if (!bounds.width || !bounds.height) return;
    const scale = Math.min(0.24, 300 / bounds.width, 210 / bounds.height);
    const width = Math.max(1, Math.round(bounds.width * scale));
    const height = Math.max(1, Math.round(bounds.height * scale));
    if (output && width === canvas.width && height === canvas.height) return;

    canvas.width = width;
    canvas.height = height;
    coordinates = new Float32Array(width * height * 2);
    shades = new Float32Array(width * height);
    output = context.createImageData(width, height);

    for (let y = 0; y < height; y++) {
      for (let x = 0; x < width; x++) {
        const i = y * width + x;
        const u = (x - width * 0.5) / height;
        const v = y / height - 0.5;
        const [a, b] = vortex(u, v, 0.42, -0.13, 4.4, 4.5);
        const [s, t] = vortex(a, b, -0.58, 0.29, -3.2, 5.9);
        coordinates[i * 2] =
          17 * (t + s * 0.35 + 0.13 * Math.sin(s * 4 + t * 1.4));
        coordinates[i * 2 + 1] = 3 * s - 2.6 * t;
        const grain = (threshold[(x % 4) + (y % 4) * 4] - 7.5) / 16;
        const edge = Math.min(
          1,
          ((u * height) / width) ** 2 * 2.5 + v * v * 2.1,
        );
        shades[i] = grain * 1.35 - edge * 5.5;
      }
    }
    paint();
  }

  function paint() {
    if (!output) return;
    const pixels = output.data;
    for (let i = 0; i < shades.length; i++) {
      const bend = Math.sin(coordinates[i * 2 + 1] + phase * 0.4);
      const arc = coordinates[i * 2] + phase + bend * 1.1;
      const band =
        0.5 + 0.36 * Math.sin(arc) + 0.12 * Math.sin(arc * 2.2 - bend);
      const ink =
        inks[Math.min(inks.length - 1, Math.floor(band * inks.length))];
      const grain = shades[i];
      const pixel = i * 4;
      pixels[pixel] = ink[0] + grain;
      pixels[pixel + 1] = ink[1] + grain;
      pixels[pixel + 2] = ink[2] + grain;
      pixels[pixel + 3] = 255;
    }
    context.putImageData(output, 0, 0);
  }

  function syncMotion() {
    window.clearInterval(timer);
    if (!motion.matches && !document.hidden) {
      // Eight low-resolution frames per second suit the ink's very slow drift.
      timer = window.setInterval(() => {
        phase += 0.007;
        paint();
      }, 125);
    }
  }

  resize();
  new ResizeObserver(resize).observe(canvas);
  motion.addEventListener("change", syncMotion);
  document.addEventListener("visibilitychange", syncMotion);
  syncMotion();
})();
