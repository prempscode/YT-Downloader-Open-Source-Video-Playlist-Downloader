(() => {
  const canvas = document.querySelector("#valley-canvas");
  const context = canvas && canvas.getContext("2d", { alpha: false });
  if (!canvas || !context) {
    throw new Error("Fernhollow could not initialize its canvas.");
  }

  const ui = document.querySelector("#ui");
  const loader = document.querySelector("#loader");
  const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const state = {
    width: 0,
    height: 0,
    pixelRatio: 1,
    time: 0,
    previousTime: 0,
    camera: 0,
    cameraTarget: 0,
    hover: 0,
    hoverTarget: 0,
    cursorX: -10000,
    cursorY: -10000,
    pointerActive: false,
    dragging: false,
    lastTouchY: 0,
    introShown: false,
    plants: [],
    stars: [],
  };

  let seed = 12041989;
  function random() {
    seed = (seed * 1664525 + 1013904223) >>> 0;
    return seed / 4294967296;
  }

  const flowerColors = ["#d9b8ff", "#9fe7d2", "#f0d7a1", "#b9d9ff", "#e7a9c2"];
  for (let index = 0; index < 1150; index += 1) {
    state.plants.push({
      x: random() * 2 - 1,
      depth: random(),
      phase: random() * Math.PI * 2,
      size: .45 + random() * .8,
      color: flowerColors[Math.floor(random() * flowerColors.length)],
      leaf: random() < .31,
      petals: 4 + Math.floor(random() * 3),
    });
  }
  for (let index = 0; index < 150; index += 1) {
    state.stars.push({
      x: random(),
      y: random() * .52,
      size: .35 + random() * 1.1,
      phase: random() * Math.PI * 2,
    });
  }

  function resize() {
    const bounds = canvas.getBoundingClientRect();
    state.width = Math.max(1, bounds.width);
    state.height = Math.max(1, bounds.height);
    state.pixelRatio = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.round(state.width * state.pixelRatio);
    canvas.height = Math.round(state.height * state.pixelRatio);
    context.setTransform(state.pixelRatio, 0, 0, state.pixelRatio, 0, 0);
  }

  function clamp(value, min, max) {
    return Math.max(min, Math.min(max, value));
  }

  function mix(from, to, amount) {
    return from + (to - from) * amount;
  }

  function drawRidge(base, amplitude, phase, color, frequency) {
    const { width, height } = state;
    context.beginPath();
    context.moveTo(0, height);
    for (let x = 0; x <= width + 10; x += 10) {
      const position = x / width;
      const y = base
        + Math.sin(position * frequency + phase) * amplitude
        + Math.sin(position * frequency * .43 + phase * .8) * amplitude * .53
        + Math.cos(position * frequency * 1.77 + phase * .4) * amplitude * .17;
      context.lineTo(x, y);
    }
    context.lineTo(width, height);
    context.closePath();
    context.fillStyle = color;
    context.fill();
  }

  function drawSky() {
    const { width, height, time } = state;
    const horizon = height * .48;
    const sky = context.createLinearGradient(0, 0, 0, height);
    sky.addColorStop(0, "#080d0c");
    sky.addColorStop(.46, "#111b16");
    sky.addColorStop(.78, "#15251c");
    sky.addColorStop(1, "#080d0a");
    context.fillStyle = sky;
    context.fillRect(0, 0, width, height);

    const horizonGlow = context.createRadialGradient(width * .51, horizon * 1.13, 0, width * .51, horizon * 1.13, width * .53);
    horizonGlow.addColorStop(0, "rgba(161, 181, 120, .25)");
    horizonGlow.addColorStop(.33, "rgba(76, 115, 77, .12)");
    horizonGlow.addColorStop(1, "rgba(9, 15, 11, 0)");
    context.fillStyle = horizonGlow;
    context.fillRect(0, 0, width, height);

    for (const star of state.stars) {
      const twinkle = reducedMotion ? .5 : .33 + (Math.sin(time * .65 + star.phase) + 1) * .2;
      context.globalAlpha = twinkle;
      context.fillStyle = "#e7e5cd";
      context.beginPath();
      context.arc(star.x * width, star.y * height, star.size, 0, Math.PI * 2);
      context.fill();
    }
    context.globalAlpha = 1;

    drawRidge(height * .47, height * .07, .3 + state.camera * .25, "#101914", 10);
    drawRidge(height * .51, height * .055, 2.4 + state.camera * .18, "#111d16", 13);
    drawRidge(height * .56, height * .045, 4.2 + state.camera * .12, "#132119", 17);
  }

  function drawValley() {
    const { width, height, time, camera } = state;
    const horizon = height * .48;
    const drift = Math.sin(camera * .24) * width * .035;

    const floor = context.createLinearGradient(0, horizon, 0, height);
    floor.addColorStop(0, "rgba(30, 52, 36, .55)");
    floor.addColorStop(.45, "#101d15");
    floor.addColorStop(1, "#080d09");
    context.fillStyle = floor;
    context.beginPath();
    context.moveTo(width * .47 + drift, horizon);
    context.bezierCurveTo(width * .34 + drift, height * .63, width * .13, height * .72, -width * .08, height);
    context.lineTo(width * 1.08, height);
    context.bezierCurveTo(width * .87, height * .73, width * .65 + drift, height * .63, width * .53 + drift, horizon);
    context.closePath();
    context.fill();

    const path = context.createLinearGradient(width * .5, horizon, width * .5, height);
    path.addColorStop(0, "rgba(178, 191, 131, .04)");
    path.addColorStop(.55, "rgba(144, 170, 104, .11)");
    path.addColorStop(1, "rgba(97, 130, 77, .04)");
    context.fillStyle = path;
    context.beginPath();
    context.moveTo(width * .495 + drift, horizon);
    context.bezierCurveTo(width * .45 + drift, height * .67, width * .38, height * .8, width * .31, height);
    context.lineTo(width * .72, height);
    context.bezierCurveTo(width * .62, height * .81, width * .55 + drift, height * .66, width * .505 + drift, horizon);
    context.closePath();
    context.fill();

    for (let line = -1; line <= 1; line += 2) {
      context.beginPath();
      context.moveTo(width * (.5 + line * .025) + drift, horizon + height * .03);
      context.bezierCurveTo(width * (.5 + line * .13) + drift, height * .62, width * (.5 + line * .29), height * .77, width * (.5 + line * .45), height * 1.06);
      context.strokeStyle = "rgba(184, 197, 135, .12)";
      context.lineWidth = Math.max(1, width * .0013);
      context.shadowBlur = 20;
      context.shadowColor = "rgba(163, 194, 118, .14)";
      context.stroke();
    }
    context.shadowBlur = 0;

    drawRidge(height * .79, height * .035, (reducedMotion ? 0 : time * .06) + camera * .3, "#0b120d", 21);
  }

  function projectPlant(plant) {
    const { width, height, camera } = state;
    let depth = (plant.depth - camera * .085) % 1;
    if (depth < 0) depth += 1;
    const perspective = depth * depth;
    const horizon = height * .49;
    const scale = height / 900;
    const spread = width * (.025 + perspective * .48);
    const drift = Math.sin(camera * .24) * width * .035;
    const x = width * .5 + drift + plant.x * spread;
    const y = horizon + perspective * height * .62 + Math.sin(plant.phase + camera * .7) * scale * depth * 2;
    const size = (.3 + depth * 4.8) * plant.size * scale;
    return { x, y, depth, size };
  }

  function drawPlant(plant, projection) {
    const { x, y, depth, size } = projection;
    if (y < state.height * .47 || y > state.height * 1.08) return;

    const dx = x - state.cursorX;
    const dy = y - state.cursorY;
    const distance = Math.hypot(dx, dy);
    const reach = Math.max(75, state.width * .075);
    const force = state.pointerActive ? Math.pow(clamp(1 - distance / reach, 0, 1), 2) : 0;
    const away = distance > .01 ? 1 / distance : 0;
    const hoverScatter = state.hover * (.12 + depth * .23) * Math.max(state.width, state.height);
    const repulsion = force * (8 + depth * 28);
    const pointX = x + (x - state.width * .5) * hoverScatter / Math.max(state.width, 1) + dx * away * repulsion;
    const pointY = y + (y - state.height * .58) * hoverScatter / Math.max(state.height, 1) + dy * away * repulsion;
    const grow = plant.leaf ? clamp(1.05 - depth * 1.1, .14, .95) : clamp((depth - .08) * 2.7, .12, 1);
    const bloom = size * grow;
    if (bloom < .25) return;

    const highlight = force * .8 + Math.max(0, 1 - distance / Math.max(reach * .6, 1)) * .2;
    const opacity = clamp(.25 + depth * .83, 0, .92);
    context.save();
    context.translate(pointX, pointY);
    context.rotate(plant.phase + (reducedMotion ? 0 : state.time * .04));
    context.globalAlpha = opacity;

    if (plant.leaf) {
      context.fillStyle = highlight > .06 ? "#c4dfa2" : "#799967";
      context.beginPath();
      context.ellipse(0, 0, bloom * 1.25, Math.max(.45, bloom * .43), 0, 0, Math.PI * 2);
      context.fill();
      context.strokeStyle = "rgba(224, 232, 183, .43)";
      context.lineWidth = Math.max(.35, bloom * .09);
      context.beginPath();
      context.moveTo(-bloom, 0);
      context.lineTo(bloom, 0);
      context.stroke();
    } else {
      const color = highlight > .12 ? "#f2e7b5" : plant.color;
      context.shadowBlur = Math.min(20, bloom * (2 + highlight * 4));
      context.shadowColor = color;
      for (let petal = 0; petal < plant.petals; petal += 1) {
        context.save();
        context.rotate((Math.PI * 2 * petal) / plant.petals);
        context.fillStyle = color;
        context.beginPath();
        context.ellipse(0, -bloom * .55, Math.max(.45, bloom * .27), Math.max(.7, bloom * .57), 0, 0, Math.PI * 2);
        context.fill();
        context.restore();
      }
      context.shadowBlur = Math.min(18, bloom * 3);
      context.fillStyle = highlight > .12 ? "#fff3c6" : "#e2d89e";
      context.beginPath();
      context.arc(0, 0, Math.max(.7, bloom * .2), 0, Math.PI * 2);
      context.fill();
    }
    context.restore();
  }

  function drawPlants() {
    const projections = state.plants.map((plant) => ({ plant, projection: projectPlant(plant) }));
    projections.sort((a, b) => a.projection.depth - b.projection.depth);
    for (const item of projections) drawPlant(item.plant, item.projection);
  }

  function drawVignette(speed) {
    const { width, height } = state;
    const vignette = context.createRadialGradient(width * .5, height * .48, height * .13, width * .5, height * .48, Math.max(width, height) * (.67 - speed * .1));
    vignette.addColorStop(0, "rgba(0, 0, 0, 0)");
    vignette.addColorStop(.72, "rgba(0, 0, 0, .08)");
    vignette.addColorStop(1, `rgba(0, 0, 0, ${.55 + speed * .15})`);
    context.fillStyle = vignette;
    context.fillRect(0, 0, width, height);
  }

  function render(now) {
    const elapsed = state.previousTime ? Math.min((now - state.previousTime) / 1000, .05) : 0;
    state.previousTime = now;
    state.time += elapsed;

    if (!reducedMotion && state.hoverTarget < .01) {
      state.cameraTarget += elapsed * .012;
    }
    const oldCamera = state.camera;
    state.camera = mix(state.camera, state.cameraTarget, 1 - Math.exp(-elapsed * 2.8));
    state.hover = mix(state.hover, state.hoverTarget, 1 - Math.exp(-elapsed * 2.2));

    context.setTransform(state.pixelRatio, 0, 0, state.pixelRatio, 0, 0);
    drawSky();
    drawValley();
    drawPlants();
    drawVignette(Math.min(1, Math.abs(state.camera - oldCamera) * 300));

    if (!state.introShown && state.time > .85) {
      state.introShown = true;
      if (loader) loader.classList.add("gone");
      window.setTimeout(() => {
        if (ui) ui.classList.add("on");
      }, 400);
    }

    window.requestAnimationFrame(render);
  }

  function startHoverTransition() {
    state.hoverTarget = 1;
    window.dispatchEvent(new CustomEvent("fern-hollow-transition", { detail: { active: true } }));
  }

  function stopHoverTransition() {
    state.hoverTarget = 0;
    window.dispatchEvent(new CustomEvent("fern-hollow-transition", { detail: { active: false } }));
  }

  canvas.addEventListener("pointermove", (event) => {
    if (event.pointerType === "touch") {
      if (!state.dragging) return;
      const delta = event.clientY - state.lastTouchY;
      state.cameraTarget -= delta * .0012;
      state.lastTouchY = event.clientY;
      return;
    }
    state.pointerActive = true;
    state.cursorX = event.clientX;
    state.cursorY = event.clientY;
  });
  canvas.addEventListener("pointerleave", () => {
    state.pointerActive = false;
    state.cursorX = -10000;
    state.cursorY = -10000;
  });
  canvas.addEventListener("pointerdown", (event) => {
    if (event.pointerType !== "touch") return;
    state.dragging = true;
    state.lastTouchY = event.clientY;
    canvas.setPointerCapture(event.pointerId);
  });
  canvas.addEventListener("pointerup", () => { state.dragging = false; });
  canvas.addEventListener("pointercancel", () => { state.dragging = false; });
  canvas.addEventListener("wheel", (event) => {
    event.preventDefault();
    state.cameraTarget += event.deltaY * .00006;
  }, { passive: false });

  window.addEventListener("resize", resize);
  resize();
  window.fernHollowValley = {
    startHoverTransition,
    stopHoverTransition,
    isTransitioning: () => state.hoverTarget > .5 || state.hover > .05,
  };
  window.requestAnimationFrame(render);
})();
