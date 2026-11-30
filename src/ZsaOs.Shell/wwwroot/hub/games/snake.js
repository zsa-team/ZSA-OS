/**
 * ZSA OS 8.0 — ZSA LAN Snake RJ-45
 * Classic snake styled as routing an orange Cat 6A Ethernet cable across a server rack grid.
 * Root-cause fixed: local startGame(), state-driven draw(), full listener cleanup,
 * 60-240Hz delta-time stepping, ready state (no instant death), mouse click restart, zero emojis.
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

  const GRID_SIZE = 20;
  let cols = 30;
  let rows = 23;

  let snake = [];
  let dir = { x: 1, y: 0 };
  let nextDir = { x: 1, y: 0 };
  let food = { x: 12, y: 10, type: 'rj45', pts: 15 };
  let score = 0;
  let cableLengthMeters = 3;
  let mbps = 100;
  let highScore = parseInt(localStorage.getItem('zsa_snake_highscore') || '0', 10);
  let lastCoinsEarned = 0;
  let stepAccum = 0;
  let stepInterval = 9; // in 60Hz-normalized frames (150ms -> speeds up to 68ms)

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
        gameId: 'snake',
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
    cols = Math.max(10, Math.floor((canvas ? canvas.width : 600) / GRID_SIZE));
    rows = Math.max(10, Math.floor(((canvas ? canvas.height : 500) - 40) / GRID_SIZE));

    const startY = Math.floor(rows / 2);
    snake = [
      { x: 6, y: startY },
      { x: 5, y: startY },
      { x: 4, y: startY }
    ];
    dir = { x: 1, y: 0 };
    nextDir = { x: 1, y: 0 };
    score = 0;
    cableLengthMeters = 3;
    mbps = 100;
    lastCoinsEarned = 0;
    stepInterval = 9;
    stepAccum = 0;
    lastTs = 0;

    spawnFood();
  }

  function startGame(initialDir) {
    if (!canvas || !ctx) return;
    if (animationId) {
      cancelAnimationFrame(animationId);
      animationId = null;
    }
    resetGame();
    if (initialDir && !(initialDir.x === -1 && initialDir.y === 0)) {
      nextDir = initialDir;
    }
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

  function spawnFood() {
    let valid = false;
    let newX = 0;
    let newY = 0;
    let attempts = 0;

    while (!valid && attempts < 500) {
      attempts++;
      newX = Math.floor(Math.random() * cols);
      newY = Math.floor(Math.random() * rows);
      valid = !snake.some(segment => segment.x === newX && segment.y === newY);
    }

    const isGoldenSwitch = Math.random() < 0.2;
    food = {
      x: newX,
      y: newY,
      type: isGoldenSwitch ? 'switch' : 'rj45',
      pts: isGoldenSwitch ? 50 : 15
    };
  }

  function update(dt) {
    if (gameState !== 'playing') return;

    stepAccum += dt;
    if (stepAccum < stepInterval) return;
    stepAccum -= stepInterval;

    dir = nextDir;
    const head = { x: snake[0].x + dir.x, y: snake[0].y + dir.y };

    if (head.x < 0 || head.x >= cols || head.y < 0 || head.y >= rows) {
      gameOver();
      return;
    }

    if (snake.some(seg => seg.x === head.x && seg.y === head.y)) {
      gameOver();
      return;
    }

    snake.unshift(head);

    if (head.x === food.x && head.y === food.y) {
      score += food.pts;
      cableLengthMeters += 2;
      mbps += food.type === 'switch' ? 500 : 100;
      playSound(food.type === 'switch' ? 'pass' : 'coin');

      if (stepInterval > 4.2 && snake.length % 4 === 0) {
        stepInterval = Math.max(4.2, stepInterval - 0.6);
      }

      spawnFood();
    } else {
      snake.pop();
    }
  }

  function draw() {
    if (!ctx || !canvas) return;

    ctx.clearRect(0, 0, canvas.width, canvas.height);

    ctx.fillStyle = '#090c13';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    ctx.strokeStyle = 'rgba(255, 255, 255, 0.045)';
    ctx.lineWidth = 1;
    for (let c = 0; c <= cols; c++) {
      ctx.beginPath();
      ctx.moveTo(c * GRID_SIZE, 0);
      ctx.lineTo(c * GRID_SIZE, rows * GRID_SIZE);
      ctx.stroke();
    }
    for (let r = 0; r <= rows; r++) {
      ctx.beginPath();
      ctx.moveTo(0, r * GRID_SIZE);
      ctx.lineTo(cols * GRID_SIZE, r * GRID_SIZE);
      ctx.stroke();
    }

    drawFood();
    drawCableSnake();
    drawHUD();

    if (gameState === 'ready') {
      drawOverlay(
        'LAN SNAKE RJ-45',
        'Poprowadź skrętkę Cat 6A przez szafę serwerową. Steruj WASD lub Strzałkami.',
        'Gotowy do gry — Kliknij lub naciśnij SPACJĘ',
        '#f97316'
      );
    } else if (gameState === 'paused') {
      drawOverlay(
        'PAUZA',
        'Montaż okablowania został wstrzymany.',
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
    ctx.roundRect(canvas.width / 2 - 240, canvas.height / 2 - 96, 480, 192, 14);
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
    ctx.roundRect(canvas.width / 2 - 230, 96, 460, 294, 14);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#ef4444';
    ctx.font = '800 26px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('ZWARCIE W RACKU', canvas.width / 2, 144);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '500 14px "Segoe UI", sans-serif';
    ctx.fillText('Kabel Ethernet uległ załamaniu lub uderzył w obudowę.', canvas.width / 2, 176);

    ctx.fillStyle = '#94a3b8';
    ctx.font = '600 16px "Segoe UI", sans-serif';
    ctx.fillText(`Zamontowano: ${cableLengthMeters} m kabla   •   ${mbps} Mbps`, canvas.width / 2, 214);
    ctx.fillText(`Wynik: ${score} pkt   •   Rekord: ${highScore}`, canvas.width / 2, 242);

    ctx.fillStyle = '#facc15';
    ctx.font = '800 19px "Segoe UI", sans-serif';
    ctx.fillText(`+${lastCoinsEarned} ZSA Coins za okablowanie serwera`, canvas.width / 2, 282);

    ctx.fillStyle = '#f97316';
    ctx.beginPath();
    ctx.roundRect(canvas.width / 2 - 150, 314, 300, 44, 8);
    ctx.fill();

    ctx.fillStyle = '#ffffff';
    ctx.font = '700 15px "Segoe UI", sans-serif';
    ctx.fillText('ROZPOCZNIJ MONTAŻ (Spacja / Klik)', canvas.width / 2, 341);
    ctx.restore();
  }

  function drawFood() {
    const px = food.x * GRID_SIZE;
    const py = food.y * GRID_SIZE;

    ctx.save();
    if (food.type === 'switch') {
      ctx.fillStyle = '#facc15';
      ctx.strokeStyle = '#ca8a04';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.roundRect(px + 2, py + 2, GRID_SIZE - 4, GRID_SIZE - 4, 3);
      ctx.fill();
      ctx.stroke();

      ctx.fillStyle = (Date.now() % 300 < 150) ? '#22c55e' : '#15803d';
      ctx.fillRect(px + 4, py + 5, 3, 3);
      ctx.fillRect(px + 9, py + 5, 3, 3);
      ctx.fillRect(px + 14, py + 5, 3, 3);
    } else {
      ctx.fillStyle = '#38bdf8';
      ctx.strokeStyle = '#0284c7';
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.roundRect(px + 3, py + 3, GRID_SIZE - 6, GRID_SIZE - 6, 2);
      ctx.fill();
      ctx.stroke();

      ctx.fillStyle = '#facc15';
      for (let p = 0; p < 4; p++) {
        ctx.fillRect(px + 5 + p * 3, py + 5, 2, 5);
      }
    }
    ctx.restore();
  }

  function drawCableSnake() {
    ctx.save();
    for (let i = 0; i < snake.length; i++) {
      const seg = snake[i];
      const px = seg.x * GRID_SIZE;
      const py = seg.y * GRID_SIZE;

      if (i === 0) {
        ctx.fillStyle = '#f97316';
        ctx.strokeStyle = '#facc15';
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.roundRect(px + 1, py + 1, GRID_SIZE - 2, GRID_SIZE - 2, 4);
        ctx.fill();
        ctx.stroke();

        ctx.fillStyle = '#e2e8f0';
        ctx.fillRect(px + 6, py + 6, 8, 8);
      } else {
        ctx.fillStyle = '#ea580c';
        ctx.beginPath();
        ctx.roundRect(px + 2, py + 2, GRID_SIZE - 4, GRID_SIZE - 4, 2);
        ctx.fill();

        if (i % 4 === 0) {
          ctx.fillStyle = 'rgba(255, 255, 255, 0.35)';
          ctx.fillRect(px + 4, py + 8, GRID_SIZE - 8, 3);
        }
      }
    }
    ctx.restore();
  }

  function drawHUD() {
    const hudY = rows * GRID_SIZE;
    ctx.save();
    ctx.fillStyle = '#0e131e';
    ctx.fillRect(0, hudY, canvas.width, canvas.height - hudY);

    ctx.strokeStyle = 'rgba(255, 255, 255, 0.12)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(0, hudY);
    ctx.lineTo(canvas.width, hudY);
    ctx.stroke();

    ctx.fillStyle = '#f1f5f9';
    ctx.font = '700 12px "Segoe UI", sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText(`Przepustowość: ${mbps} Mbps`, 14, hudY + 24);

    ctx.fillStyle = '#f97316';
    ctx.fillText(`Kabel: ${cableLengthMeters}m`, 206, hudY + 24);

    ctx.fillStyle = '#facc15';
    ctx.fillText(`Punkty: ${score}`, 320, hudY + 24);

    ctx.fillStyle = '#94a3b8';
    ctx.textAlign = 'right';
    ctx.fillText(`Rekord: ${highScore}`, canvas.width - 14, hudY + 24);
    ctx.restore();
  }

  function gameOver() {
    gameState = 'gameover';
    playSound('fail');

    if (score > highScore) {
      highScore = score;
      localStorage.setItem('zsa_snake_highscore', highScore.toString());
    }

    lastCoinsEarned = Math.max(1, Math.floor(score / 15));

    if (typeof onRewardCallback === 'function') {
      onRewardCallback('snake', score, lastCoinsEarned);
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

    if (e.code === 'ArrowUp' || e.code === 'KeyW') {
      if (e.code === 'ArrowUp') e.preventDefault();
      if (gameState === 'ready') startGame({ x: 0, y: -1 });
      else if (gameState === 'playing' && dir.y === 0) nextDir = { x: 0, y: -1 };
    } else if (e.code === 'ArrowDown' || e.code === 'KeyS') {
      if (e.code === 'ArrowDown') e.preventDefault();
      if (gameState === 'ready') startGame({ x: 0, y: 1 });
      else if (gameState === 'playing' && dir.y === 0) nextDir = { x: 0, y: 1 };
    } else if (e.code === 'ArrowLeft' || e.code === 'KeyA') {
      if (e.code === 'ArrowLeft') e.preventDefault();
      if (gameState === 'playing' && dir.x === 0) nextDir = { x: -1, y: 0 };
    } else if (e.code === 'ArrowRight' || e.code === 'KeyD') {
      if (e.code === 'ArrowRight') e.preventDefault();
      if (gameState === 'ready') startGame({ x: 1, y: 0 });
      else if (gameState === 'playing' && dir.x === 0) nextDir = { x: 1, y: 0 };
    } else if (e.code === 'Space') {
      e.preventDefault();
      if (gameState === 'ready' || gameState === 'gameover') {
        startGame();
      } else if (gameState === 'paused') {
        resumeGame();
      }
    } else if (e.code === 'KeyP') {
      e.preventDefault();
      if (gameState === 'playing') pauseGame();
      else if (gameState === 'paused') resumeGame();
    }
  }

  function handlePointerDown() {
    if (!isGameActiveForInput()) return;
    if (gameState === 'ready' || gameState === 'gameover') {
      startGame();
    } else if (gameState === 'paused') {
      resumeGame();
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

  window.ZsaSnakeGame = {
    mount: mount,
    unmount: unmount,
    init: mount,
    stop: unmount,
    start: function () { startGame(); },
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
        gameId: 'snake',
        state: gameState,
        score: score,
        highScore: highScore,
        coinsEarned: lastCoinsEarned
      };
    }
  };
})();
