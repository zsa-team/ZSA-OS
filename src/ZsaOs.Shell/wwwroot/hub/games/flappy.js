/**
 * ZSA OS 8.0 — ZSA Flappy Kanapka
 * Flappy-style flying school sandwich through stacks of INF.03 textbooks.
 * Root-cause fixed: local startGame(), state-driven draw(), full listener cleanup,
 * 60-240Hz delta-time physics, ready state (no instant death), zero emojis.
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

  let score = 0;
  let highScore = parseInt(localStorage.getItem('zsa_flappy_highscore') || '0', 10);
  let lastCoinsEarned = 0;
  let pipes = [];
  let particles = [];
  let pipeTimer = 0;

  const bird = {
    x: 100,
    y: 230,
    vy: 0,
    gravity: 0.42,
    jump: -7.4,
    radius: 17,
    angle: 0
  };

  const PIPE_WIDTH = 64;
  const PIPE_GAP = 140;
  const PIPE_SPEED = 2.65;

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
        gameId: 'flappy',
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
    score = 0;
    lastCoinsEarned = 0;
    pipes = [];
    particles = [];
    pipeTimer = 45;
    lastTs = 0;
    bird.x = canvas ? Math.round(canvas.width * 0.18) : 108;
    bird.y = canvas ? Math.round(canvas.height * 0.46) : 230;
    bird.vy = 0;
    bird.angle = 0;
  }

  function startGame(withInitialFlap) {
    if (!canvas || !ctx) return;
    if (animationId) {
      cancelAnimationFrame(animationId);
      animationId = null;
    }
    resetGame();
    gameState = 'playing';
    lastTs = 0;
    if (withInitialFlap) {
      bird.vy = bird.jump * 0.85;
      playSound('coin');
    }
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

  function flap() {
    if (gameState === 'ready' || gameState === 'gameover') {
      startGame(true);
      return;
    }
    if (gameState === 'paused') {
      resumeGame();
      return;
    }
    bird.vy = bird.jump;
    playSound('coin');

    for (let i = 0; i < 4; i++) {
      particles.push({
        x: bird.x - 10,
        y: bird.y,
        vx: -Math.random() * 3 - 1,
        vy: (Math.random() - 0.5) * 3,
        size: Math.random() * 3 + 2,
        alpha: 1,
        color: '#facc15'
      });
    }
  }

  function spawnPipe() {
    const minH = 60;
    const maxH = Math.max(minH + 20, canvas.height - 24 - PIPE_GAP - minH);
    const topHeight = Math.floor(Math.random() * (maxH - minH) + minH);

    pipes.push({
      x: canvas.width + 12,
      topHeight: topHeight,
      bottomY: topHeight + PIPE_GAP,
      passed: false
    });
  }

  function update(dt) {
    if (gameState !== 'playing') return;

    bird.vy += bird.gravity * dt;
    bird.y += bird.vy * dt;
    bird.angle = Math.max(-0.5, Math.min(Math.PI / 4, bird.vy * 0.08));

    if (bird.y + bird.radius >= canvas.height - 24 || bird.y - bird.radius <= 0) {
      gameOver();
      return;
    }

    pipeTimer += dt;
    if (pipeTimer >= 96) {
      spawnPipe();
      pipeTimer -= 96;
    }

    for (let i = pipes.length - 1; i >= 0; i--) {
      const p = pipes[i];
      p.x -= PIPE_SPEED * dt;

      if (!p.passed && p.x + PIPE_WIDTH < bird.x) {
        p.passed = true;
        score++;
        playSound('pass');
      }

      if (checkPipeCollision(bird, p)) {
        gameOver();
        return;
      }

      if (p.x + PIPE_WIDTH < -24) {
        pipes.splice(i, 1);
      }
    }

    for (let i = particles.length - 1; i >= 0; i--) {
      const pt = particles[i];
      pt.x += pt.vx * dt;
      pt.y += pt.vy * dt;
      pt.alpha -= 0.03 * dt;
      if (pt.alpha <= 0) {
        particles.splice(i, 1);
      }
    }
  }

  function checkPipeCollision(b, p) {
    const pad = 3;
    if (
      b.x + b.radius - pad > p.x &&
      b.x - b.radius + pad < p.x + PIPE_WIDTH &&
      b.y - b.radius + pad < p.topHeight
    ) {
      return true;
    }

    if (
      b.x + b.radius - pad > p.x &&
      b.x - b.radius + pad < p.x + PIPE_WIDTH &&
      b.y + b.radius - pad > p.bottomY
    ) {
      return true;
    }

    return false;
  }

  function draw() {
    if (!ctx || !canvas) return;

    ctx.clearRect(0, 0, canvas.width, canvas.height);

    const bgGrad = ctx.createLinearGradient(0, 0, 0, canvas.height);
    bgGrad.addColorStop(0, '#090c13');
    bgGrad.addColorStop(1, '#131926');
    ctx.fillStyle = bgGrad;
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = 'rgba(255, 255, 255, 0.045)';
    ctx.font = '20px monospace';
    ctx.textAlign = 'left';
    ctx.fillText('<?php echo "ZSA"; ?>', 28, 84);
    ctx.fillText('SELECT * FROM kanapki;', 220, 185);
    ctx.fillText('display: flex;', 110, 325);

    for (const p of pipes) {
      drawTextbookPipe(p);
    }

    ctx.fillStyle = '#f97316';
    ctx.fillRect(0, canvas.height - 24, canvas.width, 24);
    ctx.fillStyle = '#090c13';
    ctx.font = 'bold 10px monospace';
    ctx.textAlign = 'left';
    ctx.fillText('PODŁOGA PRACOWNI INFORMATYCZNEJ AT MANS', 16, canvas.height - 8);

    for (const pt of particles) {
      ctx.save();
      ctx.globalAlpha = Math.max(0, pt.alpha);
      ctx.fillStyle = pt.color;
      ctx.beginPath();
      ctx.arc(pt.x, pt.y, pt.size, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    drawSandwichBird();
    drawHUD();

    if (gameState === 'ready') {
      drawOverlay(
        'FLAPPY KANAPKA',
        'Przeleć kanapką ze sklepiku między stosami podręczników INF.03.',
        'Gotowy do gry — Kliknij lub naciśnij SPACJĘ',
        '#f97316'
      );
    } else if (gameState === 'paused') {
      drawOverlay(
        'PAUZA',
        'Lot kanapki został wstrzymany.',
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
    ctx.roundRect(canvas.width / 2 - 230, canvas.height / 2 - 96, 460, 192, 14);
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
    ctx.strokeStyle = 'rgba(239, 68, 68, 0.55)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 220, 100, 440, 286, 14);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#ef4444';
    ctx.font = '800 26px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('KANAPKA SPADŁA', canvas.width / 2, 150);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '500 14px "Segoe UI", sans-serif';
    ctx.fillText('Podręcznik INF.03 okazał się zbyt twardą przeszkodą.', canvas.width / 2, 184);

    ctx.fillStyle = '#94a3b8';
    ctx.font = '600 17px "Segoe UI", sans-serif';
    ctx.fillText(`Wynik: ${score} pkt   •   Najlepszy: ${highScore}`, canvas.width / 2, 226);

    ctx.fillStyle = '#facc15';
    ctx.font = '800 19px "Segoe UI", sans-serif';
    ctx.fillText(`+${lastCoinsEarned} ZSA Coins zarobione`, canvas.width / 2, 266);

    ctx.fillStyle = '#f97316';
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 140, 300, 280, 44, 8);
    ctx.fill();

    ctx.fillStyle = '#ffffff';
    ctx.font = '700 15px "Segoe UI", sans-serif';
    ctx.fillText('LEĆ PONOWNIE (Spacja / Klik)', canvas.width / 2, 327);
    ctx.restore();
  }

  function drawTextbookPipe(p) {
    ctx.save();
    ctx.fillStyle = '#1e3a8a';
    ctx.strokeStyle = '#38bdf8';
    ctx.lineWidth = 2;
    ctx.fillRect(p.x, 0, PIPE_WIDTH, p.topHeight);
    ctx.strokeRect(p.x, 0, PIPE_WIDTH, p.topHeight);

    ctx.fillStyle = '#facc15';
    ctx.fillRect(p.x + 4, p.topHeight - 16, PIPE_WIDTH - 8, 4);
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 10px monospace';
    ctx.textAlign = 'left';
    ctx.fillText('INF.03', p.x + 11, p.topHeight - 24);

    const bottomH = canvas.height - 24 - p.bottomY;
    ctx.fillStyle = '#1e3a8a';
    ctx.fillRect(p.x, p.bottomY, PIPE_WIDTH, bottomH);
    ctx.strokeRect(p.x, p.bottomY, PIPE_WIDTH, bottomH);

    ctx.fillStyle = '#facc15';
    ctx.fillRect(p.x + 4, p.bottomY + 12, PIPE_WIDTH - 8, 4);
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 10px monospace';
    ctx.fillText('INF.03', p.x + 11, p.bottomY + 30);
    ctx.restore();
  }

  function drawSandwichBird() {
    ctx.save();
    ctx.translate(bird.x, bird.y);
    ctx.rotate(bird.angle);

    ctx.fillStyle = '#d97706';
    ctx.beginPath();
    ctx.roundRect(-20, -14, 40, 10, 4);
    ctx.fill();

    ctx.fillStyle = '#22c55e';
    ctx.fillRect(-22, -4, 44, 4);

    ctx.fillStyle = '#f43f5e';
    ctx.fillRect(-20, 0, 40, 4);

    ctx.fillStyle = '#facc15';
    ctx.fillRect(-22, 4, 44, 4);

    ctx.fillStyle = '#b45309';
    ctx.beginPath();
    ctx.roundRect(-20, 8, 40, 8, 4);
    ctx.fill();

    ctx.fillStyle = '#f8fafc';
    ctx.beginPath();
    ctx.ellipse(-6, -6, 10, 6, Math.PI / 4, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#090c13';
    ctx.beginPath();
    ctx.arc(10, -8, 2.5, 0, Math.PI * 2);
    ctx.fill();

    ctx.restore();
  }

  function drawHUD() {
    ctx.save();
    ctx.fillStyle = '#ffffff';
    ctx.font = '800 34px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.shadowColor = 'rgba(0, 0, 0, 0.7)';
    ctx.shadowBlur = 6;
    ctx.fillText(score.toString(), canvas.width / 2, 52);

    ctx.shadowBlur = 0;
    ctx.font = '600 12px "Segoe UI", sans-serif';
    ctx.fillStyle = '#94a3b8';
    ctx.fillText(`Najlepszy: ${highScore}`, canvas.width / 2, 74);
    ctx.restore();
  }

  function gameOver() {
    gameState = 'gameover';
    playSound('fail');

    if (score > highScore) {
      highScore = score;
      localStorage.setItem('zsa_flappy_highscore', highScore.toString());
    }

    lastCoinsEarned = Math.max(1, score * 2);

    if (typeof onRewardCallback === 'function') {
      onRewardCallback('flappy', score, lastCoinsEarned);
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

    update(dt);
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
      flap();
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
    flap();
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

  window.ZsaFlappyGame = {
    mount: mount,
    unmount: unmount,
    init: mount,
    stop: unmount,
    start: function () { startGame(false); },
    pause: pauseGame,
    resume: resumeGame,
    togglePause: function () {
      if (gameState === 'playing') pauseGame();
      else if (gameState === 'paused') resumeGame();
      else startGame(true);
    },
    restart: function () {
      startGame(true);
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
        gameId: 'flappy',
        state: gameState,
        score: score,
        highScore: highScore,
        coinsEarned: lastCoinsEarned
      };
    }
  };
})();
