/**
 * ZSA OS 8.0 — ZSA Corridor Runner (Bieg Korytarzem ZSA)
 * Delta-time side-scroller through the AT MANS school corridor.
 * Root-cause fixed: local startGame(), state-driven draw(), full listener cleanup,
 * 60-240Hz delta-time physics, ready state, zero emojis.
 */
(function () {
  'use strict';

  let canvas = null;
  let ctx = null;
  let animationId = null;
  let lastTs = 0;
  let gameState = 'ready'; // 'ready' | 'playing' | 'paused' | 'gameover'
  let onRewardCallback = null;
  let onHudUpdateCallback = null;

  // Game state
  let score = 0;
  let distance = 0;
  let coinsCollected = 0;
  let donutsCollected = 0;
  let lastCoinsEarned = 0;
  let speed = 6;
  let highScore = parseInt(localStorage.getItem('zsa_runner_highscore') || '0', 10);
  let sugarRushTimer = 0; // seconds of invincibility from donut

  // Player state
  const player = {
    x: 90,
    y: 276,
    width: 44,
    height: 64,
    vy: 0,
    jumpPower: -13.5,
    gravity: 0.65,
    isGrounded: true,
    runFrame: 0,
    animTimer: 0
  };

  let groundY = 340;
  let obstacles = [];
  let collectibles = [];
  let particles = [];
  let bgOffset = 0;
  let nextObstacleDist = 180;
  let nextCollectibleDist = 90;

  const OBSTACLE_TYPES = [
    { type: 'kartkowka', label: 'Kartkówka INF.03', width: 34, height: 42, color: '#ef4444', text: '1!' },
    { type: 'router', label: 'Zepsuty Router', width: 48, height: 28, color: '#f97316', text: 'ERR' },
    { type: 'pacholek', label: 'Mokry Korytarz', width: 30, height: 46, color: '#f59e0b', text: '!' }
  ];

  function playSound(name) {
    if (window.ZsaBridge && typeof window.ZsaBridge.playSound === 'function') {
      window.ZsaBridge.playSound(name);
    }
  }

  function isGameActiveForInput() {
    const tab = document.getElementById('tab-games');
    if (!tab || !tab.classList.contains('active')) return false;
    const lock = document.getElementById('game-lock-overlay');
    if (lock && lock.style.display !== 'none') return false;
    const ae = document.activeElement;
    if (ae && (ae.tagName === 'INPUT' || ae.tagName === 'TEXTAREA' || ae.tagName === 'SELECT' || ae.isContentEditable)) {
      return false;
    }
    return true;
  }

  function notifyHud() {
    if (typeof onHudUpdateCallback === 'function') {
      onHudUpdateCallback({
        gameId: 'runner',
        state: gameState,
        isRunning: gameState === 'playing',
        isPaused: gameState === 'paused',
        score: score,
        highScore: highScore,
        coinsEarned: lastCoinsEarned
      });
    }
  }

  function resetGame() {
    groundY = canvas ? Math.max(260, canvas.height - 60) : 340;
    score = 0;
    distance = 0;
    coinsCollected = 0;
    donutsCollected = 0;
    lastCoinsEarned = 0;
    speed = 6;
    sugarRushTimer = 0;
    obstacles = [];
    collectibles = [];
    particles = [];
    bgOffset = 0;
    nextObstacleDist = 200;
    nextCollectibleDist = 110;
    lastTs = 0;

    player.y = groundY - player.height;
    player.vy = 0;
    player.isGrounded = true;
    player.runFrame = 0;
    player.animTimer = 0;
  }

  function startGame() {
    if (!canvas || !ctx) return;
    if (animationId) {
      cancelAnimationFrame(animationId);
      animationId = null;
    }
    resetGame();
    gameState = 'playing';
    lastTs = 0;
    notifyHud();
    animationId = requestAnimationFrame(loop);
  }

  function pauseGame() {
    if (gameState !== 'playing') return;
    gameState = 'paused';
    if (animationId) {
      cancelAnimationFrame(animationId);
      animationId = null;
    }
    draw();
    notifyHud();
  }

  function resumeGame() {
    if (gameState !== 'paused') return;
    gameState = 'playing';
    lastTs = 0;
    notifyHud();
    animationId = requestAnimationFrame(loop);
  }

  function jump() {
    if (gameState !== 'playing') return;
    if (player.isGrounded) {
      player.vy = player.jumpPower;
      player.isGrounded = false;
      playSound('coin');
      createJumpDust(player.x + player.width / 2, groundY);
    }
  }

  function createJumpDust(x, y) {
    for (let i = 0; i < 6; i++) {
      particles.push({
        x: x,
        y: y,
        vx: (Math.random() - 0.5) * 3 - 2,
        vy: -Math.random() * 2,
        radius: Math.random() * 3 + 2,
        alpha: 0.8,
        color: '#cbd5e1'
      });
    }
  }

  function createSparks(x, y, color) {
    for (let i = 0; i < 12; i++) {
      particles.push({
        x: x,
        y: y,
        vx: (Math.random() - 0.5) * 6,
        vy: (Math.random() - 0.5) * 6 - 2,
        radius: Math.random() * 3 + 2,
        alpha: 1,
        color: color || '#facc15'
      });
    }
  }

  function spawnObstacle() {
    const template = OBSTACLE_TYPES[Math.floor(Math.random() * OBSTACLE_TYPES.length)];
    obstacles.push({
      x: canvas.width + 20,
      y: groundY - template.height,
      width: template.width,
      height: template.height,
      type: template.type,
      label: template.label,
      color: template.color,
      text: template.text
    });
  }

  function spawnCollectible() {
    const isDonut = Math.random() < 0.22;
    const elevated = Math.random() < 0.45;
    collectibles.push({
      x: canvas.width + 20,
      y: elevated ? groundY - player.height - 40 : groundY - 30,
      radius: isDonut ? 14 : 11,
      type: isDonut ? 'donut' : 'coin',
      val: isDonut ? 30 : 10,
      angle: 0
    });
  }

  function update(dt, dtSec) {
    if (gameState !== 'playing') return;

    distance += (speed * 0.5) * dt;
    const distInt = Math.floor(distance);
    score = Math.floor(distInt / 5) + (coinsCollected * 15) + (donutsCollected * 50);

    // Speed progression
    speed = 6 + Math.min(8, distInt / 1500);

    if (sugarRushTimer > 0) {
      sugarRushTimer = Math.max(0, sugarRushTimer - dtSec);
    }

    // Player physics (delta-time scaled)
    player.vy += player.gravity * dt;
    player.y += player.vy * dt;

    if (player.y >= groundY - player.height) {
      player.y = groundY - player.height;
      player.vy = 0;
      player.isGrounded = true;
    }

    player.animTimer += dt;
    if (player.animTimer >= 6) {
      player.animTimer -= 6;
      player.runFrame = (player.runFrame + 1) % 4;
    }

    // Background offset
    bgOffset = (bgOffset + speed * dt) % 800;

    // Obstacles logic
    nextObstacleDist -= speed * dt;
    if (nextObstacleDist <= 0) {
      spawnObstacle();
      nextObstacleDist = 210 + Math.random() * 220;
    }

    for (let i = obstacles.length - 1; i >= 0; i--) {
      const obs = obstacles[i];
      obs.x -= speed * dt;

      if (obs.type === 'router' && Math.random() < 0.12 * dt) {
        createSparks(obs.x + obs.width / 2, obs.y + 10, '#f97316');
      }

      if (checkCollision(player, obs)) {
        if (sugarRushTimer > 0) {
          createSparks(obs.x + obs.width / 2, obs.y + obs.height / 2, '#f97316');
          obstacles.splice(i, 1);
          score += 20;
          continue;
        } else {
          gameOver();
          return;
        }
      }

      if (obs.x + obs.width < -50) {
        obstacles.splice(i, 1);
      }
    }

    // Collectibles logic
    nextCollectibleDist -= speed * dt;
    if (nextCollectibleDist <= 0) {
      spawnCollectible();
      nextCollectibleDist = 140 + Math.random() * 160;
    }

    for (let i = collectibles.length - 1; i >= 0; i--) {
      const col = collectibles[i];
      col.x -= speed * dt;
      col.angle += 0.05 * dt;

      const closestX = Math.max(player.x, Math.min(col.x, player.x + player.width));
      const closestY = Math.max(player.y, Math.min(col.y, player.y + player.height));
      const distSq = (col.x - closestX) * (col.x - closestX) + (col.y - closestY) * (col.y - closestY);

      if (distSq < col.radius * col.radius) {
        if (col.type === 'donut') {
          donutsCollected++;
          sugarRushTimer = 4.0;
          playSound('pass');
          createSparks(col.x, col.y, '#f43f5e');
        } else {
          coinsCollected++;
          playSound('coin');
          createSparks(col.x, col.y, '#facc15');
        }
        collectibles.splice(i, 1);
        continue;
      }

      if (col.x + col.radius < -20) {
        collectibles.splice(i, 1);
      }
    }

    // Particles update
    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.alpha -= 0.025 * dt;
      if (p.alpha <= 0) {
        particles.splice(i, 1);
      }
    }
  }

  function checkCollision(r1, r2) {
    const pad = 6;
    return (
      r1.x + pad < r2.x + r2.width &&
      r1.x + r1.width - pad > r2.x &&
      r1.y + pad < r2.y + r2.height &&
      r1.y + r1.height - pad > r2.y
    );
  }

  function draw() {
    if (!ctx || !canvas) return;

    ctx.clearRect(0, 0, canvas.width, canvas.height);

    drawCorridorBackground();

    for (const obs of obstacles) {
      drawObstacle(obs);
    }

    for (const col of collectibles) {
      drawCollectible(col);
    }

    for (const p of particles) {
      ctx.save();
      ctx.globalAlpha = Math.max(0, p.alpha);
      ctx.fillStyle = p.color;
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.radius, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    drawPlayer();
    drawHUD();

    if (gameState === 'ready') {
      drawOverlay(
        'ZSA CORRIDOR RUNNER',
        'Przeskakuj niezapowiedziane kartkówki i zbieraj ZSA Coiny na korytarzu AT MANS.',
        'Gotowy do gry — Kliknij lub naciśnij SPACJĘ',
        '#f97316'
      );
    } else if (gameState === 'paused') {
      drawOverlay(
        'PAUZA',
        'Bieg korytarzem został wstrzymany.',
        'WZNÓW (Spacja / Klik)',
        '#38bdf8'
      );
    } else if (gameState === 'gameover') {
      drawGameOverOverlay();
    }
  }

  function drawOverlay(title, subtitle, buttonLabel, accent) {
    ctx.save();
    ctx.fillStyle = 'rgba(9, 12, 19, 0.84)';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = '#0e131e';
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.14)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 250, canvas.height / 2 - 96, 500, 192, 14);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = accent;
    ctx.font = '800 24px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText(title, canvas.width / 2, canvas.height / 2 - 42);

    ctx.fillStyle = '#cbd5e1';
    ctx.font = '500 13px "Segoe UI", sans-serif';
    ctx.fillText(subtitle, canvas.width / 2, canvas.height / 2 - 8);

    ctx.fillStyle = accent;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 185, canvas.height / 2 + 22, 370, 44, 8);
    ctx.fill();

    ctx.fillStyle = '#090c13';
    ctx.font = '800 14px "Segoe UI", sans-serif';
    ctx.fillText(buttonLabel, canvas.width / 2, canvas.height / 2 + 49);
    ctx.restore();
  }

  function drawGameOverOverlay() {
    ctx.save();
    ctx.fillStyle = 'rgba(9, 12, 19, 0.88)';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = '#0e131e';
    ctx.strokeStyle = 'rgba(239, 68, 68, 0.5)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 240, 62, 480, 276, 14);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#ef4444';
    ctx.font = '800 28px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('KONIEC BIEGU', canvas.width / 2, 110);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '500 14px "Segoe UI", sans-serif';
    ctx.fillText('Złapała Cię jedynka z INF.03 lub potknąłeś się o router.', canvas.width / 2, 142);

    ctx.fillStyle = '#94a3b8';
    ctx.font = '600 16px "Segoe UI", sans-serif';
    ctx.fillText(`Dystans: ${Math.floor(distance)} m   •   Wynik: ${score} pkt   •   Rekord: ${highScore}`, canvas.width / 2, 184);

    ctx.fillStyle = '#facc15';
    ctx.font = '800 19px "Segoe UI", sans-serif';
    ctx.fillText(`+${lastCoinsEarned} ZSA Coins dodane do portfela`, canvas.width / 2, 224);

    ctx.fillStyle = '#f97316';
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 145, 256, 290, 44, 8);
    ctx.fill();

    ctx.fillStyle = '#ffffff';
    ctx.font = '700 15px "Segoe UI", sans-serif';
    ctx.fillText('ZAGRAJ PONOWNIE (Spacja / Klik)', canvas.width / 2, 283);

    ctx.restore();
  }

  function drawCorridorBackground() {
    const grad = ctx.createLinearGradient(0, 0, 0, groundY);
    grad.addColorStop(0, '#090c13');
    grad.addColorStop(1, '#131926');
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, canvas.width, groundY);

    ctx.fillStyle = '#e2e8f0';
    for (let x = -(bgOffset % 200); x < canvas.width + 100; x += 200) {
      ctx.fillRect(x, 10, 80, 6);
      const glow = ctx.createLinearGradient(x, 16, x, 130);
      glow.addColorStop(0, 'rgba(248, 250, 252, 0.09)');
      glow.addColorStop(1, 'rgba(248, 250, 252, 0)');
      ctx.fillStyle = glow;
      ctx.beginPath();
      ctx.moveTo(x - 20, 16);
      ctx.lineTo(x + 100, 16);
      ctx.lineTo(x + 130, 130);
      ctx.lineTo(x - 50, 130);
      ctx.closePath();
      ctx.fill();
      ctx.fillStyle = '#e2e8f0';
    }

    for (let x = -(bgOffset % 400); x < canvas.width + 200; x += 400) {
      ctx.fillStyle = '#0e131e';
      ctx.fillRect(x + 30, 120, 90, groundY - 120);
      ctx.strokeStyle = '#243049';
      ctx.lineWidth = 2;
      ctx.strokeRect(x + 30, 120, 90, groundY - 120);

      ctx.fillStyle = '#f97316';
      ctx.fillRect(x + 45, 140, 60, 20);
      ctx.fillStyle = '#090c13';
      ctx.font = 'bold 10px monospace';
      ctx.textAlign = 'left';
      ctx.fillText('S. 606', x + 55, 154);

      ctx.fillStyle = '#151e30';
      ctx.fillRect(x + 160, 160, 180, groundY - 160);
      for (let l = 0; l < 3; l++) {
        ctx.strokeStyle = '#243049';
        ctx.strokeRect(x + 160 + l * 60, 160, 58, groundY - 160);
        ctx.fillStyle = '#090c13';
        ctx.fillRect(x + 172 + l * 60, 175, 34, 4);
        ctx.fillRect(x + 172 + l * 60, 183, 34, 4);
      }
    }

    const floorGrad = ctx.createLinearGradient(0, groundY, 0, canvas.height);
    floorGrad.addColorStop(0, '#1a2234');
    floorGrad.addColorStop(1, '#090c13');
    ctx.fillStyle = floorGrad;
    ctx.fillRect(0, groundY, canvas.width, canvas.height - groundY);

    ctx.fillStyle = '#f97316';
    ctx.fillRect(0, groundY, canvas.width, 3);

    ctx.strokeStyle = 'rgba(249, 115, 22, 0.22)';
    ctx.lineWidth = 1;
    for (let x = -(bgOffset % 60); x < canvas.width + 60; x += 60) {
      ctx.beginPath();
      ctx.moveTo(x, groundY);
      ctx.lineTo(x - 40, canvas.height);
      ctx.stroke();
    }
  }

  function drawPlayer() {
    ctx.save();
    ctx.translate(player.x, player.y);

    if (sugarRushTimer > 0) {
      ctx.strokeStyle = `hsl(${(Date.now() / 4) % 360}, 90%, 60%)`;
      ctx.lineWidth = 4;
      ctx.beginPath();
      ctx.arc(player.width / 2, player.height / 2, player.height / 1.5, 0, Math.PI * 2);
      ctx.stroke();
    }

    ctx.fillStyle = '#f97316';
    ctx.beginPath();
    ctx.roundRect(-8, 16, 14, 28, 4);
    ctx.fill();

    ctx.fillStyle = '#1e3a8a';
    ctx.beginPath();
    ctx.roundRect(4, 18, 30, 26, 6);
    ctx.fill();

    ctx.fillStyle = '#facc15';
    ctx.font = 'bold 8px sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText('ZSA', 11, 33);

    ctx.fillStyle = '#ffd1a4';
    ctx.beginPath();
    ctx.arc(19, 10, 10, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#090c13';
    ctx.beginPath();
    ctx.arc(19, 8, 11, Math.PI, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#090c13';
    ctx.fillRect(23, 8, 3, 3);

    ctx.strokeStyle = '#0f172a';
    ctx.lineWidth = 5;
    ctx.lineCap = 'round';

    const legCycle = player.isGrounded ? Math.sin(player.runFrame * Math.PI / 2) : 0.8;
    ctx.beginPath();
    ctx.moveTo(12, 44);
    ctx.lineTo(12 - legCycle * 12, 60);
    ctx.stroke();

    ctx.beginPath();
    ctx.moveTo(26, 44);
    ctx.lineTo(26 + legCycle * 12, 60);
    ctx.stroke();

    ctx.restore();
  }

  function drawObstacle(obs) {
    ctx.save();
    ctx.translate(obs.x, obs.y);

    if (obs.type === 'kartkowka') {
      ctx.fillStyle = '#f8fafc';
      ctx.strokeStyle = '#ef4444';
      ctx.lineWidth = 2;
      ctx.fillRect(0, 0, obs.width, obs.height);
      ctx.strokeRect(0, 0, obs.width, obs.height);

      ctx.fillStyle = '#dc2626';
      ctx.font = 'bold 20px monospace';
      ctx.textAlign = 'left';
      ctx.fillText('1!', 7, 26);

      ctx.strokeStyle = '#cbd5e1';
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.moveTo(6, 33); ctx.lineTo(28, 33);
      ctx.moveTo(6, 37); ctx.lineTo(24, 37);
      ctx.stroke();
    } else if (obs.type === 'router') {
      ctx.fillStyle = '#1e293b';
      ctx.fillRect(0, 8, obs.width, obs.height - 8);
      ctx.strokeStyle = '#475569';
      ctx.lineWidth = 1.5;
      ctx.strokeRect(0, 8, obs.width, obs.height - 8);

      ctx.strokeStyle = '#94a3b8';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(6, 8); ctx.lineTo(0, 0);
      ctx.moveTo(obs.width - 6, 8); ctx.lineTo(obs.width, 0);
      ctx.stroke();

      ctx.fillStyle = (Date.now() % 400 < 200) ? '#ef4444' : '#7f1d1d';
      ctx.beginPath();
      ctx.arc(10, 17, 3, 0, Math.PI * 2);
      ctx.fill();
    } else {
      ctx.fillStyle = '#f97316';
      ctx.beginPath();
      ctx.moveTo(obs.width / 2, 0);
      ctx.lineTo(obs.width, obs.height);
      ctx.lineTo(0, obs.height);
      ctx.closePath();
      ctx.fill();

      ctx.fillStyle = '#f8fafc';
      ctx.fillRect(5, 18, obs.width - 10, 6);
      ctx.fillRect(8, 32, obs.width - 16, 6);
    }

    ctx.restore();
  }

  function drawCollectible(col) {
    ctx.save();
    ctx.translate(col.x, col.y);

    if (col.type === 'donut') {
      ctx.fillStyle = '#92400e';
      ctx.beginPath();
      ctx.arc(0, 0, col.radius, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = '#ec4899';
      ctx.beginPath();
      ctx.arc(0, 0, col.radius * 0.75, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = '#090c13';
      ctx.beginPath();
      ctx.arc(0, 0, col.radius * 0.25, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = '#ffffff';
      ctx.fillRect(-5, -6, 2, 2);
      ctx.fillRect(4, -4, 2, 2);
      ctx.fillRect(2, 4, 2, 2);
    } else {
      ctx.rotate(col.angle);
      ctx.fillStyle = '#facc15';
      ctx.beginPath();
      ctx.arc(0, 0, col.radius, 0, Math.PI * 2);
      ctx.fill();

      ctx.strokeStyle = '#ca8a04';
      ctx.lineWidth = 2;
      ctx.stroke();

      ctx.fillStyle = '#090c13';
      ctx.font = 'bold 9px monospace';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText('Z', 0, 0);
    }

    ctx.restore();
  }

  function drawHUD() {
    ctx.save();
    ctx.fillStyle = 'rgba(9, 12, 19, 0.85)';
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.roundRect(14, 12, 390, 38, 8);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#f1f5f9';
    ctx.font = '700 13px "Segoe UI", sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText(`Dystans: ${Math.floor(distance)} m`, 26, 35);

    ctx.fillStyle = '#facc15';
    ctx.fillText(`Monety: ${coinsCollected}`, 168, 35);

    ctx.fillStyle = '#f472b6';
    ctx.fillText(`Pączki: ${donutsCollected}`, 280, 35);

    ctx.textAlign = 'right';
    ctx.fillStyle = '#94a3b8';
    ctx.font = '600 12px "Segoe UI", sans-serif';
    ctx.fillText(`Rekord: ${highScore}`, canvas.width - 18, 35);

    if (sugarRushTimer > 0) {
      ctx.fillStyle = 'rgba(244, 63, 94, 0.2)';
      ctx.strokeStyle = '#f43f5e';
      ctx.beginPath();
      ctx.roundRect(canvas.width / 2 - 190, 60, 380, 28, 6);
      ctx.fill();
      ctx.stroke();

      ctx.fillStyle = '#fda4af';
      ctx.font = '800 12px "Segoe UI", sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(`[CUKROWY SZAŁ] NIEZNISZCZALNOŚĆ: ${sugarRushTimer.toFixed(1)}s`, canvas.width / 2, 79);
    }

    ctx.restore();
  }

  function gameOver() {
    gameState = 'gameover';
    playSound('fail');

    if (score > highScore) {
      highScore = score;
      localStorage.setItem('zsa_runner_highscore', highScore.toString());
    }

    lastCoinsEarned = Math.max(1, Math.floor(score / 35) + coinsCollected);

    if (typeof onRewardCallback === 'function') {
      onRewardCallback('runner', score, lastCoinsEarned);
    }
    notifyHud();
  }

  function loop(ts) {
    if (gameState !== 'playing') {
      animationId = null;
      draw();
      return;
    }

    const dtSec = lastTs ? Math.min(0.05, (ts - lastTs) / 1000) : (1 / 60);
    lastTs = ts;
    const dt = dtSec * 60;

    update(dt, dtSec);
    draw();
    notifyHud();

    if (gameState === 'playing') {
      animationId = requestAnimationFrame(loop);
    } else {
      animationId = null;
    }
  }

  function handleKeyDown(e) {
    if (!isGameActiveForInput()) return;

    if (e.code === 'Space' || e.code === 'ArrowUp' || e.code === 'KeyW') {
      e.preventDefault();
      if (gameState === 'ready' || gameState === 'gameover') {
        startGame();
      } else if (gameState === 'paused') {
        resumeGame();
      } else {
        jump();
      }
    } else if (e.code === 'KeyP') {
      e.preventDefault();
      if (gameState === 'playing') pauseGame();
      else if (gameState === 'paused') resumeGame();
    } else if (e.code === 'ArrowDown' || e.code === 'ArrowLeft' || e.code === 'ArrowRight') {
      e.preventDefault();
    }
  }

  function handlePointerDown() {
    if (!isGameActiveForInput()) return;
    if (gameState === 'ready' || gameState === 'gameover') {
      startGame();
    } else if (gameState === 'paused') {
      resumeGame();
    } else {
      jump();
    }
  }

  function unmount() {
    if (animationId) {
      cancelAnimationFrame(animationId);
      animationId = null;
    }
    gameState = 'ready';
    window.removeEventListener('keydown', handleKeyDown);
    if (canvas) {
      canvas.removeEventListener('pointerdown', handlePointerDown);
    }
  }

  function mount(canvasElement, onReward, onHudUpdate) {
    unmount();
    canvas = canvasElement;
    ctx = canvas ? canvas.getContext('2d') : null;
    onRewardCallback = onReward || null;
    onHudUpdateCallback = onHudUpdate || null;
    if (!canvas || !ctx) return;

    window.addEventListener('keydown', handleKeyDown);
    canvas.addEventListener('pointerdown', handlePointerDown);

    resetGame();
    gameState = 'ready';
    draw();
    notifyHud();
  }

  window.ZsaRunnerGame = {
    mount: mount,
    unmount: unmount,
    init: mount,
    stop: unmount,
    start: startGame,
    pause: pauseGame,
    resume: resumeGame,
    togglePause: function () {
      if (gameState === 'playing') pauseGame();
      else if (gameState === 'paused') resumeGame();
      else startGame();
    },
    restart: function () {
      startGame();
    },
    isRunning: function () {
      return gameState === 'playing';
    },
    isPaused: function () {
      return gameState === 'paused';
    },
    getState: function () {
      return gameState;
    },
    getStats: function () {
      return {
        gameId: 'runner',
        state: gameState,
        score: score,
        highScore: highScore,
        coinsEarned: lastCoinsEarned
      };
    }
  };
})();
