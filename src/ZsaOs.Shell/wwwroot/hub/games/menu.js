(() => {
  const tokens = { paper:'--zsa-canvas', sheet:'--zsa-surface', ink:'--zsa-text', muted:'--zsa-text-muted',
    rule:'--zsa-border', accent:'--zsa-orange', onAccent:'--zsa-text-dark' };
  const colors = {};
  function readColors() {
    const styles = getComputedStyle(document.body);
    for (const [role, token] of Object.entries(tokens)) colors[role] = styles.getPropertyValue(token).trim();
  }
  readColors();
  new MutationObserver(readColors).observe(document.body, {attributes:true, attributeFilter:['class']});

  window.ZsaGameMenu = {
    draw(ctx, title, description, action, results = []) {
      const {width, height} = ctx.canvas;
      const panelWidth = Math.min(544, width - 32);
      const panelHeight = 178 + results.length * 22;
      const x = Math.round((width - panelWidth) / 2);
      const y = Math.round((height - panelHeight) / 2);
      const left = x + 24;
      const textWidth = panelWidth - 48;
      ctx.save();
      ctx.fillStyle = colors.paper;
      ctx.globalAlpha = .9;
      ctx.fillRect(0, 0, width, height);
      ctx.globalAlpha = 1;
      ctx.fillStyle = colors.sheet;
      ctx.fillRect(x, y, panelWidth, panelHeight);
      ctx.lineWidth = 1;
      ctx.strokeStyle = colors.rule;
      ctx.strokeRect(x + .5, y + .5, panelWidth - 1, panelHeight - 1);
      ctx.fillStyle = colors.accent;
      ctx.fillRect(x, y, 42, 3);
      ctx.textAlign = 'left';
      ctx.textBaseline = 'alphabetic';
      ctx.fillStyle = colors.ink;
      ctx.font = '32px Georgia, serif';
      ctx.fillText(title, left, y + 51, textWidth);
      ctx.fillStyle = colors.muted;
      ctx.font = '15px "Segoe UI", sans-serif';
      ctx.fillText(description, left, y + 81, textWidth);
      results.forEach((value, index) => ctx.fillText(value, left, y + 110 + index * 22, textWidth));
      const buttonY = y + panelHeight - 58;
      ctx.font = '600 15px "Segoe UI", sans-serif';
      const buttonWidth = Math.min(textWidth, Math.ceil(ctx.measureText(action).width) + 32);
      ctx.fillStyle = colors.accent;
      ctx.fillRect(left, buttonY, buttonWidth, 36);
      ctx.fillStyle = colors.onAccent;
      ctx.fillText(action, left + 16, buttonY + 23, buttonWidth - 32);
      ctx.restore();
    }
  };
})();
