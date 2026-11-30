/**
 * ZSA OS 8.0 — INF.03 Bug Blaster
 * Top-down arcade server-defense bug shooter.
 * Root-cause fixed: local startGame(), state-driven draw(), full listener cleanup,
 * 60-240Hz delta-time physics, dynamic player.y, ready state, zero emojis.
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
  let bugsKilled = 0;
  let serverHealth = 100;
  let highScore = parseInt(localStorage.getItem('zsa_bugblaster_highscore') || '0', 10);
  let lastCoinsEarned = 0;
  let wave = 1;
  let autoFire = false;
  let rapidFireTimer = 0;

  // Player ship (Server Terminal)
  const player = {
    x: 400,
    y: 442,
    width: 50,
    height: 32,
    speed: 7.2,
    vx: 0
  };

  const keys = { left: false, right: false, shoot: false };
  let lasers = [];
  let bugs = [];
  let particles = [];
  let spawnCooldown = 55;
  let lastShotTime = 0;

  const BUG_TYPES = [
    { label: 'Brak ;', color: '#ef4444', hp: 1, pts: 10, speed: 1.7 },
    { label: '404', color: '#f97316', hp: 1, pts: 15, speed: 2.1 },
    { label: 'NaN', color: '#eab308', hp: 2, pts: 25, speed: 1.45 },
    { label: 'Undefined', color: '#ec4899', hp: 2, pts: 30, speed: 1.55 },
    { label: 'DROP TABLE', color: '#dc2626', hp: 3, pts: 50, speed: 1.15 },
    { label: 'SegFault', color: '#a855f7', hp: 4, pts: 80, speed: 0.95 }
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
        gameId: 'bugblaster',
        state: gameState,
        isRunning: gameState === 'playing',
        isPaused: gameState === 'paused',
        score: score,
        highScore: highScore,
        coinsEarned: lastCoinsEarned,
        autoFire: autoFire
      });
    }
  }

  function resetGame() {
    score = 0;
    bugsKilled = 0;
    serverHealth = 100;
    lastCoinsEarned = 0;
    wave = 1;
    rapidFireTimer = 0;
    lasers = [];
    bugs = [];
    particles = [];
    spawnCooldown = 48;
    lastShotTime = 0;
    lastTs = 0;
    keys.left = false;
    keys.right = false;
    keys.shoot = false;

    player.x = (canvas ? canvas.width : 800) / 2;
    player.y = (canvas ? canvas.height : 500) - 58;
    player.vx = 0;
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
    keys.left = false;
    keys.right = false;
    keys.shoot = false;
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

  function spawnBug() {
    const t = BUG_TYPES[Math.min(BUG_TYPES.length - 1, Math.floor(Math.random() * (2 + wave)))];
    const width = Math.max(54, t.label.length * 10 + 18);
    const x = Math.random() * Math.max(40, canvas.width - width - 40) + 20;

    bugs.push({
      x: x,
      y: -30,
      width: width,
      height: 26,
      label: t.label,
      color: t.color,
      hp: t.hp,
      maxHp: t.hp,
      pts: t.pts,
      speed: t.speed + (wave * 0.14)
    });
  }

  function shootLaser() {
    const now = performance.now();
    const interval = rapidFireTimer > 0 ? 110 : 210;
    if (now - lastShotTime < interval) return;
    lastShotTime = now;

    playSound('coin');

    if (rapidFireTimer > 0) {
      lasers.push({ x: player.x - 14, y: player.y - 6, vy: -9.5, text: ';' });
      lasers.push({ x: player.x, y: player.y - 12, vy: -10, text: '{}' });
      lasers.push({ x: player.x + 14, y: player.y - 6, vy: -9.5, text: ';' });
    } else {
      lasers.push({ x: player.x, y: player.y - 10, vy: -9, text: ';' });
    }
  }

  function createExplosion(x, y, color) {
    for (let i = 0; i < 14; i++) {
      particles.push({
        x: x,
        y: y,
        vx: (Math.random() - 0.5) * 6,
        vy: (Math.random() - 0.5) * 6,
        radius: Math.random() * 3 + 2,
        alpha: 1,
        color: color || '#22c55e'
      });
    }
  }

  function update(dt, dtSec) {
    if (gameState !== 'playing') return;

    if (rapidFireTimer > 0) {
      rapidFireTimer = Math.max(0, rapidFireTimer - dtSec);
    }

    if (keys.left) player.x -= player.speed * dt;
    if (keys.right) player.x += player.speed * dt;
    player.x = Math.max(player.width / 2 + 12, Math.min(canvas.width - player.width / 2 - 12, player.x));

    if (keys.shoot || autoFire) {
      shootLaser();
    }

    for (let i = lasers.length - 1; i >= 0; i--) {
      const l = lasers[i];
      l.y += l.vy * dt;
      if (l.y < -20) {
        lasers.splice(i, 1);
      }
    }

    spawnCooldown -= dt;
    if (spawnCooldown <= 0) {
      spawnBug();
      spawnCooldown = Math.max(22, 60 - wave * 4);
    }

    for (let i = bugs.length - 1; i >= 0; i--) {
      const b = bugs[i];
      b.y += b.speed * dt;

      let destroyed = false;
      for (let j = lasers.length - 1; j >= 0; j--) {
        const l = lasers[j];
        if (
          l.x >= b.x - 6 &&
          l.x <= b.x + b.width + 6 &&
          l.y >= b.y &&
          l.y <= b.y + b.height + 8
        ) {
          b.hp--;
          lasers.splice(j, 1);
          createExplosion(l.x, l.y, '#22c55e');

          if (b.hp <= 0) {
            bugsKilled++;
            score += b.pts;
            createExplosion(b.x + b.width / 2, b.y + b.height / 2, b.color);
            playSound('pass');

            if (Math.random() < 0.12) {
              rapidFireTimer = 5.0;
            }

            if (bugsKilled % 15 === 0) {
              wave++;
            }

            bugs.splice(i, 1);
            destroyed = true;
            break;
          }
        }
      }

      if (destroyed) continue;

      if (b.y + b.height >= canvas.height - 36) {
        serverHealth -= 15;
        playSound('alarm');
        createExplosion(b.x + b.width / 2, canvas.height - 36, '#ef4444');
        bugs.splice(i, 1);

        if (serverHealth <= 0) {
          serverHealth = 0;
          gameOver();
          return;
        }
      }
    }

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.alpha -= 0.03 * dt;
      if (p.alpha <= 0) {
        particles.splice(i, 1);
      }
    }
  }

  function draw() {
    if (!ctx || !canvas) return;

    ctx.clearRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = '#090c13';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.strokeStyle = 'rgba(255, 255, 255, 0.04)';
    ctx.lineWidth = 1;
    for (let y = 0; y < canvas.height; y += 32) {
      ctx.beginPath();
      ctx.moveTo(0, y);
      ctx.lineTo(canvas.width, y);
      ctx.stroke();
    }

    drawServerBase();

    for (const l of lasers) {
      ctx.fillStyle = '#22c55e';
      ctx.font = 'bold 15px monospace';
      ctx.textAlign = 'center';
      ctx.fillText(l.text, l.x, l.y);
      ctx.fillStyle = 'rgba(34, 197, 94, 0.35)';
      ctx.fillRect(l.x - 1, l.y + 4, 2, 10);
    }

    for (const b of bugs) {
      drawBug(b);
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
        'INF.03 BUG BLASTER',
        'Broń szkolnego serwera AT MANS przed błędami składni i DROP TABLE. Steruj myszą lub A/D + SPACJA.',
        'Gotowy do gry — Kliknij lub naciśnij SPACJĘ',
        '#f97316'
      );
    } else if (gameState === 'paused') {
      drawOverlay(
        'PAUZA',
        'Obrona serwera została wstrzymana.',
        'WZNÓW (Spacja / Klik)',
        '#38bdf8'
      );
    } else if (gameState === 'gameover') {
      drawGameOverOverlay();
    }
  }

  function drawOverlay(title, subtitle, buttonLabel, accent) {
    ctx.save();
    ctx.fillStyle = 'rgba(9, 12, 19, 0.85)';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = '#0e131e';
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.14)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 270, canvas.height / 2 - 98, 540, 196, 14);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = accent;
    ctx.font = '800 24px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText(title, canvas.width / 2, canvas.height / 2 - 44);

    ctx.fillStyle = '#cbd5e1';
    ctx.font = '500 12.5px "Segoe UI", sans-serif';
    ctx.fillText(subtitle, canvas.width / 2, canvas.height / 2 - 8);

    ctx.fillStyle = accent;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 190, canvas.height / 2 + 22, 380, 44, 8);
    ctx.fill();

    ctx.fillStyle = '#090c13';
    ctx.font = '800 14px "Segoe UI", sans-serif';
    ctx.fillText(buttonLabel, canvas.width / 2, canvas.height / 2 + 49);
    ctx.restore();
  }

  function drawGameOverOverlay() {
    ctx.save();
    ctx.fillStyle = 'rgba(9, 12, 19, 0.9)';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = '#0e131e';
    ctx.strokeStyle = 'rgba(239, 68, 68, 0.55)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 250, 96, 500, 300, 14);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#ef4444';
    ctx.font = '800 26px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('AWARIA SERWERA MANS (HTTP 500)', canvas.width / 2, 146);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '500 14px "Segoe UI", sans-serif';
    ctx.fillText('Błędy z INF.03 przeciążyły serwerownię technikum.', canvas.width / 2, 178);

    ctx.fillStyle = '#94a3b8';
    ctx.font = '600 16px "Segoe UI", sans-serif';
    ctx.fillText(`Zlikwidowane błędy: ${bugsKilled}   •   Fala: ${wave}`, canvas.width / 2, 218);
    ctx.fillText(`Wynik końcowy: ${score} pkt   •   Rekord: ${highScore}`, canvas.width / 2, 246);

    ctx.fillStyle = '#facc15';
    ctx.font = '800 19px "Segoe UI", sans-serif';
    ctx.fillText(`+${lastCoinsEarned} ZSA Coins za naprawę kodu`, canvas.width / 2, 286);

    ctx.fillStyle = '#f97316';
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 150, 318, 300, 44, 8);
    ctx.fill();

    ctx.fillStyle = '#ffffff';
    ctx.font = '700 15px "Segoe UI", sans-serif';
    ctx.fillText('NAPRAW PONOWNIE (Spacja / Klik)', canvas.width / 2, 345);
    ctx.restore();
  }

  function drawServerBase() {
    const bottomH = 36;
    ctx.fillStyle = '#0e131e';
    ctx.fillRect(0, canvas.height - bottomH, canvas.width, bottomH);

    ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
    ctx.strokeRect(10, canvas.height - 25, canvas.width - 20, 15);

    const fillW = Math.max(0, (canvas.width - 24) * (serverHealth / 100));
    ctx.fillStyle = serverHealth > 50 ? '#22c55e' : (serverHealth > 25 ? '#eab308' : '#ef4444');
    ctx.fillRect(12, canvas.height - 23, fillW, 11);

    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 10px monospace';
    ctx.textAlign = 'center';
    ctx.fillText(`STAN SERWERA MANS: ${serverHealth}%`, canvas.width / 2, canvas.height - 14);
  }

  function drawPlayer() {
    ctx.save();
    ctx.translate(player.x, player.y);

    ctx.fillStyle = '#1e3a8a';
    ctx.beginPath();
    ctx.moveTo(0, -player.height / 2);
    ctx.lineTo(player.width / 2, player.height / 2);
    ctx.lineTo(-player.width / 2, player.height / 2);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = '#f97316';
    ctx.lineWidth = 2;
    ctx.stroke();

    ctx.fillStyle = '#facc15';
    ctx.fillRect(-3, -player.height / 2 - 6, 6, 8);

    ctx.fillStyle = rapidFireTimer > 0 ? '#f43f5e' : '#22c55e';
    ctx.beginPath();
    ctx.arc(0, 4, 6, 0, Math.PI * 2);
    ctx.fill();

    ctx.restore();
  }

  function drawBug(b) {
    ctx.save();
    ctx.translate(b.x, b.y);

    ctx.fillStyle = 'rgba(14, 19, 30, 0.94)';
    ctx.strokeStyle = b.color;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.roundRect(0, 0, b.width, b.height, 6);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = b.color;
    ctx.font = 'bold 12px monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(b.label, b.width / 2, b.height / 2);

    if (b.maxHp > 1) {
      for (let i = 0; i < b.maxHp; i++) {
        ctx.fillStyle = i < b.hp ? b.color : '#334155';
        ctx.fillRect(4 + i * 8, -5, 6, 3);
      }
    }

    ctx.restore();
  }

  function drawHUD() {
    ctx.save();
    ctx.fillStyle = 'rgba(14, 19, 30, 0.88)';
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.roundRect(14, 12, 410, 36, 8);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#f1f5f9';
    ctx.font = '700 13px "Segoe UI", sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText(`Wynik: ${score}`, 26, 35);

    ctx.fillStyle = '#f97316';
    ctx.fillText(`Fala: ${wave}`, 142, 35);

    ctx.fillStyle = '#22c55e';
    ctx.fillText(`Błędy: ${bugsKilled}`, 228, 35);

    ctx.fillStyle = autoFire ? '#38bdf8' : '#64748b';
    ctx.fillText(`AUTO: ${autoFire ? 'ON' : 'OFF'}`, 332, 35);

    if (rapidFireTimer > 0) {
      ctx.fillStyle = 'rgba(249, 115, 22, 0.18)';
      ctx.strokeStyle = '#f97316';
      ctx.beginPath();
      ctx.roundRect(canvas.width / 2 - 145, 58, 290, 26, 6);
      ctx.fill();
      ctx.stroke();

      ctx.fillStyle = '#fdba74';
      ctx.font = '800 12px "Segoe UI", sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(`[KAWA BOOST] POTRÓJNY STRZAŁ (${rapidFireTimer.toFixed(1)}s)`, canvas.width / 2, 75);
    }

    ctx.fillStyle = '#94a3b8';
    ctx.font = '600 12px "Segoe UI", sans-serif';
    ctx.textAlign = 'right';
    ctx.fillText(`Rekord: ${highScore}`, canvas.width - 18, 35);

    ctx.restore();
  }

  function gameOver() {
    gameState = 'gameover';
    keys.left = false;
    keys.right = false;
    keys.shoot = false;
    playSound('fail');

    if (score > highScore) {
      highScore = score;
      localStorage.setItem('zsa_bugblaster_highscore', highScore.toString());
    }

    lastCoinsEarned = Math.max(1, Math.floor(score / 30));

    if (typeof onRewardCallback === 'function') {
      onRewardCallback('bugblaster', score, lastCoinsEarned);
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

    if (e.code === 'ArrowLeft' || e.code === 'KeyA') {
      if (e.code === 'ArrowLeft') e.preventDefault();
      keys.left = true;
    } else if (e.code === 'ArrowRight' || e.code === 'KeyD') {
      if (e.code === 'ArrowRight') e.preventDefault();
      keys.right = true;
    } else if (e.code === 'ArrowUp' || e.code === 'ArrowDown') {
      e.preventDefault();
    } else if (e.code === 'Space') {
      e.preventDefault();
      if (gameState === 'ready' || gameState === 'gameover') {
        startGame();
      } else if (gameState === 'paused') {
        resumeGame();
      } else {
        keys.shoot = true;
      }
    } else if (e.code === 'KeyP') {
      e.preventDefault();
      if (gameState === 'playing') pauseGame();
      else if (gameState === 'paused') resumeGame();
    }
  }

  function handleKeyUp(e) {
    if (e.code === 'ArrowLeft' || e.code === 'KeyA') keys.left = false;
    if (e.code === 'ArrowRight' || e.code === 'KeyD') keys.right = false;
    if (e.code === 'Space') keys.shoot = false;
  }

  function handleWindowBlur() {
    keys.left = false;
    keys.right = false;
    keys.shoot = false;
  }

  function handleMouseMove(e) {
    if (!canvas || gameState !== 'playing') return;
    const rect = canvas.getBoundingClientRect();
    if (!rect.width) return;
    const clientX = e.clientX - rect.left;
    player.x = (clientX / rect.width) * canvas.width;
  }

  function handlePointerDown() {
    if (!isGameActiveForInput()) return;
    if (gameState === 'ready' || gameState === 'gameover') {
      startGame();
    } else if (gameState === 'paused') {
      resumeGame();
    } else {
      shootLaser();
    }
  }

  function unmount() {
    if (animationId) {
      cancelAnimationFrame(animationId);
      animationId = null;
    }
    gameState = 'ready';
    keys.left = false;
    keys.right = false;
    keys.shoot = false;

    window.removeEventListener('keydown', handleKeyDown);
    window.removeEventListener('keyup', handleKeyUp);
    window.removeEventListener('blur', handleWindowBlur);
    if (canvas) {
      canvas.removeEventListener('mousemove', handleMouseMove);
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
    window.addEventListener('keyup', handleKeyUp);
    window.addEventListener('blur', handleWindowBlur);
    canvas.addEventListener('mousemove', handleMouseMove);
    canvas.addEventListener('pointerdown', handlePointerDown);

    resetGame();
    gameState = 'ready';
    draw();
    notifyHud();
  }

  window.ZsaBugBlasterGame = {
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
    toggleAutoFire: function () {
      autoFire = !autoFire;
      if (gameState !== 'playing') draw();
      notifyHud();
      return autoFire;
    },
    getAutoFire: function () {
      return autoFire;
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
        gameId: 'bugblaster',
        state: gameState,
        score: score,
        highScore: highScore,
        coinsEarned: lastCoinsEarned,
        autoFire: autoFire
      };
    }
  };
})();
