/**
 * ZSA OS 9.2.0 — Built-in Apps Controller (apps.js)
 * 1. Kalkulator ZSA (INF.03 + Free-tier division upsell gag)
 * 2. ZSA CodePad (Notatnik INF.03 + ZSA Linter + Free export badge + localStorage auto-save)
 * 3. Koło Fortuny ZSA (HTML5 Canvas prize wheel synced with wheel_spin / wheel_result)
 * 4. ZSA Radio & Soundboard (Offline WebAudio Synth Radio + 60fps Visualizer + 6 Sound Pads)
 * 5. mZSA Legitymacja Ucznia (3D Holographic Card, Privacy Shield, Local Photo Cropper & 8 Stamps)
 * 6. Librus-Gated Plan Lekcji & Terminarz Sprawdzianów (Live Bells, HellSchedule Banner, Badges, CRUD)
 * 7. Generator Wymówek dla Nauczyciela (48+ authentic Polish school/IT excuses + ZSA 24 TV broadcast)
 * 8. INF.03 Fiszkownik (40 3D Flip Flashcards with category filters & Coins mastery)
 * 9. Terminal zsa-sh v8 command extensions (haker, terminarz, wymowka, update, 603, event)
 */
(function (global) {
  'use strict';

  function icon(name, size) {
    if (global.ZsaIcons && typeof global.ZsaIcons.get === 'function') {
      return global.ZsaIcons.get(name, size || 15);
    }
    return '';
  }

  function copyTextToClipboard(text, onSuccess) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(() => {
        if (onSuccess) onSuccess();
      }).catch(() => {
        fallbackCopy(text, onSuccess);
      });
    } else {
      fallbackCopy(text, onSuccess);
    }
  }

  function fallbackCopy(text, onSuccess) {
    const tmp = document.createElement('textarea');
    tmp.value = text;
    document.body.appendChild(tmp);
    tmp.select();
    try { document.execCommand('copy'); } catch (e) { /* ignore */ }
    document.body.removeChild(tmp);
    if (onSuccess) onSuccess();
  }

  const ZsaApps = {
    _ctx: null,

    init(ctx) {
      this._ctx = ctx;
      this.calc.init(ctx);
      this.codepad.init(ctx);
      this.wheel.init(ctx);
      this.radio.init(ctx);
      this.legitymacja.init(ctx);
      this.plan.init(ctx);
      this.wymowki.init(ctx);
      this.fiszki.init(ctx);
    },

    onStateUpdate(state) {
      this.codepad.syncState(state);
      this.wheel.syncState(state);
      this.legitymacja.syncState(state);
      this.plan.syncState(state);
      this.wymowki.syncState(state);
      this.fiszki.syncState(state);
    },

    onTabChange(tabId) {
      if (tabId === 'ruletka') this.wheel.draw();
      if (tabId === 'radio') this.radio.ensureVisualizerIdle();
      if (tabId === 'legitymacja') this.legitymacja.render();
      if (tabId === 'plan') this.plan.renderAll();
      if (tabId === 'terminarz') {
        this.plan.setSubTab('terminarz', true);
        this.plan.renderAll();
      }
      if (tabId === 'fiszki') this.fiszki.render();
      if (tabId === 'wymowki') this.wymowki.renderCounter();
    },

    onWheelResult(result) {
      this.wheel.handleResult(result);
    },

    // ========================================================================
    // APP 1: KALKULATOR ZSA
    // ========================================================================
    calc: {
      current: '0',
      previous: null,
      operator: null,
      waitingForNew: false,
      history: [],
      divisionCount: 0,
      hiddenAnswer: null,
      _ctx: null,

      init(ctx) {
        this._ctx = ctx;
        this.screenEl = document.getElementById('calc-screen');
        this.exprEl = document.getElementById('calc-expression');
        this.quipEl = document.getElementById('calc-quips');
        this.vipJokeEl = document.getElementById('calc-vip-joke');
        this.historyEl = document.getElementById('calc-history-list');

        const keypad = document.getElementById('calc-keypad');
        if (keypad) {
          keypad.addEventListener('click', (e) => {
            const btn = e.target.closest('button');
            if (!btn) return;
            const val = btn.getAttribute('data-val');
            const op = btn.getAttribute('data-op');
            const action = btn.getAttribute('data-action');
            if (val !== null) this.inputDigit(val);
            else if (op !== null) this.chooseOp(op);
            else if (action) this.runAction(action);
          });
        }

        if (this.vipJokeEl) {
          this.vipJokeEl.addEventListener('click', () => this.revealVipJoke());
        }

        const clearHistBtn = document.getElementById('calc-clear-history');
        if (clearHistBtn) {
          clearHistBtn.addEventListener('click', () => {
            this.history = [];
            this.renderHistory();
          });
        }

        document.addEventListener('keydown', (e) => {
          if (!this._ctx || this._ctx.getCurrentTab() !== 'kalkulator') return;
          if (e.target && (e.target.tagName === 'INPUT' || e.target.tagName === 'TEXTAREA' || e.target.tagName === 'SELECT')) return;

          if (e.key >= '0' && e.key <= '9') {
            e.preventDefault();
            this.inputDigit(e.key);
          } else if (e.key === '.' || e.key === ',') {
            e.preventDefault();
            this.inputDigit('.');
          } else if (e.key === '+') {
            e.preventDefault();
            this.chooseOp('+');
          } else if (e.key === '-') {
            e.preventDefault();
            this.chooseOp('-');
          } else if (e.key === '*') {
            e.preventDefault();
            this.chooseOp('×');
          } else if (e.key === '/') {
            e.preventDefault();
            this.chooseOp('÷');
          } else if (e.key === '%') {
            e.preventDefault();
            this.runAction('percent');
          } else if (e.key === 'Enter' || e.key === '=') {
            e.preventDefault();
            this.runAction('equals');
          } else if (e.key === 'Backspace') {
            e.preventDefault();
            this.runAction('backspace');
          } else if (e.key === 'Escape' || e.key.toLowerCase() === 'c') {
            e.preventDefault();
            this.runAction('clear');
          }
        });

        this.render();
      },

      hideVipJoke() {
        if (this.vipJokeEl) this.vipJokeEl.style.display = 'none';
        this.hiddenAnswer = null;
      },

      revealVipJoke() {
        if (this.hiddenAnswer !== null) {
          this.current = this.hiddenAnswer;
          this.hiddenAnswer = null;
        }
        if (this.vipJokeEl) this.vipJokeEl.style.display = 'none';
        if (this.quipEl) {
          this.quipEl.textContent = 'Spokojnie, wynik odsłonięty — ale ZSA Premium (-40% rocznie) usuwa blokady na stałe.';
        }
        this.render();
      },

      inputDigit(d) {
        this.hideVipJoke();
        if (d === '.') {
          if (this.waitingForNew) {
            this.current = '0.';
            this.waitingForNew = false;
          } else if (!this.current.includes('.')) {
            this.current += '.';
          }
        } else {
          if (this.waitingForNew || this.current === '0' || this.current === 'Błąd') {
            this.current = d;
            this.waitingForNew = false;
          } else if (this.current.length < 16) {
            this.current += d;
          }
        }
        this.render();
      },

      chooseOp(op) {
        this.hideVipJoke();
        const isPremium = Boolean(this._ctx && this._ctx.getState().isPremium);
        if (op === '÷' && !isPremium) {
          if (this._ctx) {
            this._ctx.showToast('Dzielenie wymaga ZSA Premium (-40% rocznie)!', 'crown');
          }
          if (this.quipEl) {
            this.quipEl.textContent = 'Plan Free: Dzielenie wymaga ZSA Premium (-40% rocznie)! Kliknij "=" aby spróbować mimo to.';
          }
        }
        if (this.operator && !this.waitingForNew) {
          this.compute(false);
        }
        this.previous = parseFloat(this.current);
        this.operator = op;
        this.waitingForNew = true;
        this.render();
      },

      runAction(action) {
        this.hideVipJoke();
        const val = parseFloat(this.current);
        if (action === 'clear') {
          this.current = '0';
          this.previous = null;
          this.operator = null;
          this.waitingForNew = false;
          if (this.quipEl) this.quipEl.textContent = 'Wyczyszczono pamięć kalkulatora (SELECT 0).';
        } else if (action === 'backspace') {
          if (this.waitingForNew) return;
          this.current = this.current.length > 1 ? this.current.slice(0, -1) : '0';
        } else if (action === 'sqrt') {
          if (isNaN(val) || val < 0) {
            this.current = 'Błąd';
            if (this.quipEl) this.quipEl.textContent = 'Pierwiastek z liczby ujemnej? To nie matura rozszerzona.';
          } else {
            const res = this.formatNum(Math.sqrt(val));
            this.pushHistory(`√(${val})`, res);
            this.current = res;
            this.waitingForNew = true;
          }
        } else if (action === 'square') {
          if (!isNaN(val)) {
            const res = this.formatNum(val * val);
            this.pushHistory(`(${val})²`, res);
            this.current = res;
            this.waitingForNew = true;
          }
        } else if (action === 'percent') {
          if (!isNaN(val)) {
            const res = this.formatNum(val / 100);
            this.pushHistory(`${val}%`, res);
            this.current = res;
            this.waitingForNew = true;
          }
        } else if (action === 'equals') {
          this.compute(true);
        }
        this.render();
      },

      compute(isFinal) {
        if (this.operator === null || this.previous === null) return;
        const a = this.previous;
        const b = parseFloat(this.current);
        if (isNaN(a) || isNaN(b)) return;

        let res;
        if (this.operator === '+') res = a + b;
        else if (this.operator === '-') res = a - b;
        else if (this.operator === '×') res = a * b;
        else if (this.operator === '÷') {
          if (b === 0) {
            this.current = 'Błąd';
            this.previous = null;
            this.operator = null;
            this.waitingForNew = true;
            if (this.quipEl) this.quipEl.textContent = 'Dzielenie przez zero! ZSA Guardian już notuje uwagę z matematyki.';
            return;
          }
          res = a / b;
        }

        const formatted = this.formatNum(res);
        const exprStr = `${a} ${this.operator} ${b}`;
        this.pushHistory(exprStr, formatted);

        let quip = 'Wynik obliczony bez użycia ChatGPT.';
        if (this.operator === '+' && Number.isInteger(a) && Number.isInteger(b) && a >= 0 && b >= 0 && a <= 10 && b <= 10) {
          const trivialQuips = [
            'Na egzaminie INF.03 policzysz to w głowie.',
            `Naprawdę użyłeś kalkulatora do ${exprStr}? Na INF.03 policzysz to w głowie.`,
            'Asystent ZAS patrzy z politowaniem — takie sumy liczy się w pamięci.'
          ];
          if ((a === 2 && b === 2) || (a === 1 && b === 1) || Math.random() < 0.65) {
            quip = trivialQuips[Math.floor(Math.random() * trivialQuips.length)];
          }
        } else if (formatted === '603' || formatted === '404' || formatted === '1337') {
          quip = 'Kultowa liczba w środowisku Technikum MANS.';
        }

        const isPremium = Boolean(this._ctx && this._ctx.getState().isPremium);
        let triggerVipJoke = false;
        if (this.operator === '÷' && isFinal) {
          this.divisionCount++;
          if (isPremium) {
            quip = 'Dzielenie VIP odblokowane — bez żadnych ograniczeń.';
          } else if (this.divisionCount % 6 === 0 || (this.divisionCount === 2 && Math.random() < 0.35)) {
            triggerVipJoke = true;
          }
        }

        if (this.quipEl) this.quipEl.textContent = quip;

        this.previous = null;
        this.operator = null;
        this.waitingForNew = true;

        if (triggerVipJoke && this.vipJokeEl) {
          this.hiddenAnswer = formatted;
          this.current = 'VIP';
          this.vipJokeEl.style.display = 'flex';
        } else {
          this.current = formatted;
        }
      },

      formatNum(n) {
        if (!isFinite(n)) return 'Błąd';
        return String(Number(n.toPrecision(12)));
      },

      pushHistory(expr, result) {
        this.history.unshift({ expr, result });
        if (this.history.length > 25) this.history.pop();
        this.renderHistory();
      },

      renderHistory() {
        if (!this.historyEl) return;
        if (this.history.length === 0) {
          this.historyEl.innerHTML = '<div class="calc-history-empty">Brak obliczeń na taśmie. Policz coś!</div>';
          return;
        }
        this.historyEl.innerHTML = this.history.map((item, idx) => `
          <div class="calc-history-row" data-idx="${idx}" title="Kliknij, aby wstawić wynik">
            <span class="ch-expr">${escapeHtml(item.expr)} =</span>
            <span class="ch-res">${escapeHtml(item.result)}</span>
          </div>
        `).join('');

        this.historyEl.querySelectorAll('.calc-history-row').forEach(row => {
          row.onclick = () => {
            const idx = parseInt(row.getAttribute('data-idx'), 10);
            const entry = this.history[idx];
            if (entry) {
              this.hideVipJoke();
              this.current = entry.result;
              this.waitingForNew = false;
              this.render();
            }
          };
        });
      },

      render() {
        if (this.screenEl) this.screenEl.textContent = this.current;
        if (this.exprEl) {
          this.exprEl.textContent = this.operator !== null && this.previous !== null
            ? `${this.previous} ${this.operator}`
            : '\u00A0';
        }
      }
    },

    // ========================================================================
    // APP 2: ZSA CODEPAD (NOTATNIK INF.03 + ZSA LINTER)
    // ========================================================================
    codepad: {
      activeFile: 'index.html',
      _ctx: null,
      templates: {
        'index.html': `<!DOCTYPE html>
<html lang="pl">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Arkusz INF.03 — Pracownia ZSA</title>
  <link rel="stylesheet" href="style.css">
</head>
<body>
  <header>
    <h1>Portal Technikum ZSA MANS</h1>
  </header>
  <main>
    <p>Witaj na egzaminie zawodowym INF.03 bez pomocy AI!</p>
    <img src="logo_zsa.png" alt="Logo ZSA OS">
  </main>
</body>
</html>`,
        'style.css': `/* Arkusz stylów INF.03 — ZSA MANS */
* {
  box-sizing: border-box;
  margin: 0;
  padding: 0;
}

body {
  font-family: 'Segoe UI', sans-serif;
  background-color: #090c13;
  color: #f1f5f9;
}

main {
  display: flex;
  justify-content: center;
  align-items: center;
  min-height: 60vh;
}`,
        'zapytania.sql': `-- Zapytania SQL dla bazy szkola_zsa (INF.03)
SELECT imie, nazwisko, punkty
FROM uczniowie
WHERE klasa = 'AT MANS'
ORDER BY punkty DESC;

UPDATE uczniowie
SET punkty = punkty + 15
WHERE id = 7;`,
        'skrypt.php': `<?php
// Skrypt połączenia z bazą danych (INF.03)
$conn = mysqli_connect('localhost', 'root', '', 'szkola_zsa');
if (!$conn) {
    die('Błąd połączenia z bazą MANS!');
}

$sql = "SELECT imie, nazwisko FROM uczniowie WHERE punkty > 100;";
$result = mysqli_query($conn, $sql);

while ($row = mysqli_fetch_assoc($result)) {
    echo "<p>" . htmlspecialchars($row['imie']) . "</p>";
}

mysqli_close($conn);
?>`
      },

      init(ctx) {
        this._ctx = ctx;
        this.tabsEl = document.getElementById('codepad-tabs');
        this.textarea = document.getElementById('codepad-textarea');
        this.gutter = document.getElementById('codepad-gutter');
        this.lintOut = document.getElementById('codepad-lint-output');
        this.metaEl = document.getElementById('codepad-meta');
        this.saveEl = document.getElementById('codepad-save-status');

        if (!this.textarea) return;

        if (this.tabsEl) {
          this.tabsEl.addEventListener('click', (e) => {
            const btn = e.target.closest('.codepad-tab');
            if (!btn) return;
            const file = btn.getAttribute('data-file');
            if (file) this.switchFile(file);
          });
        }

        this.textarea.addEventListener('input', () => {
          this.saveCurrent();
          this.updateGutterAndMeta();
        });

        this.textarea.addEventListener('scroll', () => {
          if (this.gutter) this.gutter.scrollTop = this.textarea.scrollTop;
        });

        this.textarea.addEventListener('keydown', (e) => {
          if (e.key === 'Tab') {
            e.preventDefault();
            const start = this.textarea.selectionStart;
            const end = this.textarea.selectionEnd;
            this.textarea.value = this.textarea.value.substring(0, start) + '  ' + this.textarea.value.substring(end);
            this.textarea.selectionStart = this.textarea.selectionEnd = start + 2;
            this.saveCurrent();
            this.updateGutterAndMeta();
          }
        });

        const copyBtn = document.getElementById('codepad-copy-btn');
        if (copyBtn) {
          copyBtn.onclick = () => {
            copyTextToClipboard(this.textarea.value, () => {
              if (this._ctx) this._ctx.showToast(`Skopiowano kod z pliku ${this.activeFile}.`, 'copy');
            });
          };
        }

        const resetBtn = document.getElementById('codepad-reset-btn');
        if (resetBtn) {
          resetBtn.onclick = () => {
            this.textarea.value = this.templates[this.activeFile] || '';
            this.saveCurrent();
            this.updateGutterAndMeta();
            if (this._ctx) this._ctx.showToast(`Przywrócono szablon INF.03 dla ${this.activeFile}.`, 'refresh');
          };
        }

        const lintBtn = document.getElementById('codepad-lint-btn');
        if (lintBtn) lintBtn.onclick = () => this.runLinter();

        this.freeBadgeEl = document.getElementById('codepad-free-badge');
        this.exportBtnEl = document.getElementById('codepad-export-btn');
        if (this.exportBtnEl) {
          this.exportBtnEl.onclick = () => this.exportCurrentFile();
        }

        this.switchFile('index.html');
        this.syncState(this._ctx ? this._ctx.getState() : {});
      },

      syncState(st) {
        const isPremium = Boolean(st && st.isPremium);
        if (this.freeBadgeEl) {
          this.freeBadgeEl.style.display = isPremium ? 'none' : 'inline-flex';
        }
      },

      exportCurrentFile() {
        const isPremium = Boolean(this._ctx && this._ctx.getState().isPremium);
        if (!isPremium) {
          if (this._ctx) {
            this._ctx.showToast('Eksport plików z ZSA CodePad wymaga ZSA Premium (-40% rocznie)!', 'crown');
          }
          if (global.ZsaBridge) global.ZsaBridge.playSound('fail');
          return;
        }
        try {
          const blob = new Blob([this.textarea ? this.textarea.value : ''], { type: 'text/plain;charset=utf-8' });
          const url = URL.createObjectURL(blob);
          const a = document.createElement('a');
          a.href = url;
          a.download = this.activeFile || 'kod_zsa.txt';
          document.body.appendChild(a);
          a.click();
          document.body.removeChild(a);
          URL.revokeObjectURL(url);
          if (this._ctx) this._ctx.showToast(`Wyeksportowano plik ${this.activeFile} (ZSA Premium).`, 'download');
        } catch (e) {
          if (this._ctx) this._ctx.showToast('Nie udało się wyeksportować pliku.', 'alert');
        }
      },

      storageKey(file) {
        return `zsa_codepad_v7_${file}`;
      },

      loadFile(file) {
        try {
          const saved = localStorage.getItem(this.storageKey(file)) || localStorage.getItem(`zsa_codepad_v41_${file}`);
          if (saved !== null) return saved;
        } catch (e) { /* ignore */ }
        return this.templates[file] || '';
      },

      saveCurrent() {
        try {
          localStorage.setItem(this.storageKey(this.activeFile), this.textarea.value);
          if (this.saveEl) this.saveEl.textContent = 'Auto-zapis: zapisano';
        } catch (e) {
          if (this.saveEl) this.saveEl.textContent = 'Auto-zapis: niedostępny';
        }
      },

      switchFile(file) {
        this.activeFile = file;
        if (this.tabsEl) {
          this.tabsEl.querySelectorAll('.codepad-tab').forEach(btn => {
            btn.classList.toggle('active', btn.getAttribute('data-file') === file);
          });
        }
        this.textarea.value = this.loadFile(file);
        this.updateGutterAndMeta();
      },

      updateGutterAndMeta() {
        const val = this.textarea.value || '';
        const lines = val.split('\n').length;
        if (this.gutter) {
          let nums = '';
          for (let i = 1; i <= lines; i++) nums += i + '\n';
          this.gutter.textContent = nums;
          this.gutter.scrollTop = this.textarea.scrollTop;
        }
        if (this.metaEl) {
          this.metaEl.textContent = `Plik: ${this.activeFile} • Linie: ${lines} • Znaki: ${val.length}`;
        }
      },

      runLinter() {
        const code = this.textarea.value || '';
        const findings = [];
        const file = this.activeFile;

        if (!code.trim()) {
          findings.push({ level: 'error', tag: 'PUSTY PLIK', msg: 'Arkusz jest pusty. Egzaminator CKE nie może wystawić punktów za pusty plik.' });
        } else if (file.endsWith('.sql')) {
          const stmts = code.split(';').map(s => s.trim()).filter(Boolean);
          for (const st of stmts) {
            const clean = st.replace(/--.*$/gm, '').trim();
            if (/^DELETE\s+FROM\b/i.test(clean) && !/\bWHERE\b/i.test(clean)) {
              findings.push({ level: 'error', tag: 'ALARM SQL', msg: 'DELETE FROM bez klauzuli WHERE! Zaraz skasujesz całą bazę szkoły.' });
            }
            if (/^UPDATE\b/i.test(clean) && !/\bWHERE\b/i.test(clean)) {
              findings.push({ level: 'error', tag: 'ALARM SQL', msg: 'UPDATE bez klauzuli WHERE! Wszyscy uczniowie dostaną te same dane.' });
            }
            if (/\bDROP\s+(TABLE|DATABASE)\b/i.test(clean)) {
              findings.push({ level: 'error', tag: 'GUARDIAN SQL', msg: 'Wykryto DROP TABLE/DATABASE! ZSA Guardian już zgłasza incydent.' });
            }
            if (/SELECT\s+\*/i.test(clean)) {
              findings.push({ level: 'warn', tag: 'TIP INF.03', msg: 'Użyto SELECT *. Na egzaminie CKE często wymagają podania konkretnych nazw kolumn.' });
            }
          }
          const nonComment = code.replace(/--.*$/gm, '').trim();
          if (nonComment && !nonComment.endsWith(';')) {
            findings.push({ level: 'warn', tag: 'ŚREDNIK', msg: 'Brak średnika (;) na końcu zapytania SQL.' });
          }
        } else if (file.endsWith('.php')) {
          if (!/<\?php/i.test(code)) {
            findings.push({ level: 'error', tag: 'BRAK TAGU PHP', msg: 'Brak otwierającego znacznika <?php — serwer wyświetli kod jako zwykły tekst.' });
          }
          if (/mysqli_connect\s*\(/i.test(code) && !/mysqli_close\s*\(/i.test(code)) {
            findings.push({ level: 'warn', tag: 'ZASOBY XAMPP', msg: 'Otwarto mysqli_connect() bez mysqli_close($conn).' });
          }
          if (/mysqli_query\s*\([^)]*\$_(GET|POST)/i.test(code)) {
            findings.push({ level: 'error', tag: 'SQL INJECTION', msg: 'Bezpośrednie $_GET/$_POST w zapytaniu SQL! Użyj prepared statements lub walidacji.' });
          }
          const lines = code.split('\n');
          lines.forEach((ln, idx) => {
            const t = ln.trim();
            if (!t || t.startsWith('//') || t.startsWith('#') || t.startsWith('/*') || t.startsWith('*') || t.startsWith('<?') || t.startsWith('?>')) return;
            if (/^(echo|return|\$[a-zA-Z_]\w*\s*=)/.test(t) && !/[;{:]$/.test(t)) {
              findings.push({ level: 'warn', tag: `LINIA ${idx + 1}`, msg: 'Prawdopodobnie brakuje średnika (;) na końcu instrukcji PHP.' });
            }
          });
        } else if (file.endsWith('.html')) {
          if (!/<!DOCTYPE\s+html>/i.test(code)) findings.push({ level: 'error', tag: 'DOCTYPE', msg: 'Brak deklaracji <!DOCTYPE html> na początku dokumentu.' });
          if (!/<meta[^>]+charset/i.test(code)) findings.push({ level: 'warn', tag: 'KODOWANIE', msg: 'Brak <meta charset="UTF-8"> — polskie znaki mogą się źle wyświetlać.' });
          if (!/<meta[^>]+viewport/i.test(code)) findings.push({ level: 'warn', tag: 'RWD', msg: 'Dodaj <meta name="viewport" ...> dla poprawnej responsywności.' });
          if (/<img\b(?![^>]*\balt=)[^>]*>/i.test(code)) findings.push({ level: 'warn', tag: 'DOSTĘPNOŚĆ', msg: 'Znacznik <img> bez atrybutu alt="..." (wymóg CKE).' });
          if (!/<title>.*<\/title>/i.test(code)) findings.push({ level: 'warn', tag: 'TYTUŁ', msg: 'Brak znacznika <title> w sekcji <head>.' });
        } else if (file.endsWith('.css')) {
          const openBraces = (code.match(/\{/g) || []).length;
          const closeBraces = (code.match(/\}/g) || []).length;
          if (openBraces !== closeBraces) findings.push({ level: 'error', tag: 'KLAMRY {}', msg: `Niedomknięte klamry CSS! Otwartych: ${openBraces}, zamkniętych: ${closeBraces}.` });
          if (/!important/i.test(code)) findings.push({ level: 'warn', tag: '!IMPORTANT', msg: 'Wykryto !important — użyj czystej specyficzności selektora.' });
          const lines = code.split('\n');
          lines.forEach((ln, idx) => {
            const t = ln.trim();
            if (/^[a-z-]+\s*:\s*[^;{}]+$/i.test(t) && !t.startsWith('/*') && !t.startsWith('//')) {
              findings.push({ level: 'warn', tag: `LINIA ${idx + 1}`, msg: 'Brak średnika (;) na końcu deklaracji CSS.' });
            }
          });
        }

        if (findings.length === 0) {
          findings.push({ level: 'ok', tag: '+5 MORALE', msg: 'ZSA Linter nie znalazł żadnych błędów. Kod zgodny ze standardem egzaminu INF.03.' });
          if (global.ZsaBridge) global.ZsaBridge.playSound('pass');
        } else if (findings.some(f => f.level === 'error')) {
          if (global.ZsaBridge) global.ZsaBridge.playSound('fail');
        }

        if (this.lintOut) {
          this.lintOut.innerHTML = findings.map(f => `
            <div class="lint-item ${f.level}">
              <span class="lint-badge">${escapeHtml(f.tag)}</span>
              <div>${escapeHtml(f.msg)}</div>
            </div>
          `).join('');
        }
      }
    },

    // ========================================================================
    // APP 3: KOŁO FORTUNY ZSA (RULETKA PRZERW)
    // ========================================================================
    wheel: {
      segments: [
        { index: 0, label: '+120 Coins', short: '+120 C', color: '#EAB308', text: '#090C13', desc: 'Wielka pula ZSA Coins prosto ze sklepiku.' },
        { index: 1, label: '15 min Przepustki', short: '15m PASS', color: '#10B981', text: '#04120C', desc: '15 minut legalnego AI i gier bez alarmu.' },
        { index: 2, label: 'Kartkówka!', short: 'KARTKÓWKA', color: '#DC2626', text: '#FFFFFF', desc: 'Niezapowiedziana kartkówka z INF.03.' },
        { index: 3, label: '+50 pkt', short: '+50 PKT', color: '#2563EB', text: '#FFFFFF', desc: 'Pochwała dyrekcji w e-Dzienniku ZSA.' },
        { index: 4, label: 'Tarcza Anty-Kontrakt', short: 'TARCZA', color: '#7C3AED', text: '#FFFFFF', desc: 'Jednorazowa ochrona przed karą Guardiana.' },
        { index: 5, label: 'Reklama 15s!', short: 'REKLAMA', color: '#F97316', text: '#090C13', desc: 'Bonusowa sponsorowana reklama ZSA TV.' },
        { index: 6, label: '+40 Coins', short: '+40 C', color: '#0284C7', text: '#FFFFFF', desc: 'Drobne na kawę ZSA 500% kofeiny.' },
        { index: 7, label: '-15 pkt Podatek', short: '-15 PKT', color: '#334155', text: '#F1F5F9', desc: 'Podatek na fundusz kredy i markerów.' }
      ],
      angle: 0,
      spinning: false,
      cooldownSec: 0,
      cooldownTimer: null,
      _ctx: null,

      init(ctx) {
        this._ctx = ctx;
        this.canvas = document.getElementById('zsa-wheel-canvas');
        this.pointerEl = document.getElementById('wheel-pointer');
        this.resultEl = document.getElementById('wheel-result-banner');
        this.cooldownEl = document.getElementById('wheel-cooldown-text');
        this.btnFree = document.getElementById('btn-wheel-free');
        this.btnPaid = document.getElementById('btn-wheel-paid');
        this.legendEl = document.getElementById('wheel-legend-list');

        if (this.legendEl) {
          this.legendEl.innerHTML = this.segments.map(s => `
            <div class="wheel-legend-item">
              <span class="wheel-legend-swatch" style="background: ${s.color};"></span>
              <div>
                <div class="wl-title">${escapeHtml(s.label)}</div>
                <div class="wl-desc">${escapeHtml(s.desc)}</div>
              </div>
            </div>
          `).join('');
        }

        if (this.btnFree) this.btnFree.onclick = () => this.requestSpin(false);
        if (this.btnPaid) this.btnPaid.onclick = () => this.requestSpin(true);

        if (this.cooldownTimer) clearInterval(this.cooldownTimer);
        this.cooldownTimer = setInterval(() => {
          if (this.cooldownSec > 0) {
            this.cooldownSec--;
            this.renderButtons();
          }
        }, 1000);

        this.draw();
        this.renderButtons();
      },

      syncState(state) {
        if (typeof state.wheelCooldownRemainingSec === 'number') {
          this.cooldownSec = Math.max(0, state.wheelCooldownRemainingSec);
        }
        this.renderButtons();
      },

      renderButtons() {
        const coins = this._ctx ? this._ctx.getState().coins : 0;
        if (this.btnFree) {
          this.btnFree.disabled = this.spinning || this.cooldownSec > 0;
          if (this.cooldownSec > 0) {
            const m = Math.floor(this.cooldownSec / 60);
            const s = this.cooldownSec % 60;
            this.btnFree.innerHTML = `${icon('clock', 15)} <span>Darmowy za ${m}:${s < 10 ? '0' : ''}${s}</span>`;
          } else {
            this.btnFree.innerHTML = `${icon('wheel', 15)} <span>Zakręć za darmo (co 10 min)</span>`;
          }
        }
        if (this.btnPaid) this.btnPaid.disabled = this.spinning || coins < 20;
        if (this.cooldownEl) {
          if (this.spinning) {
            this.cooldownEl.textContent = 'Koło się kręci — losowanie nagrody...';
          } else if (this.cooldownSec > 0) {
            const m = Math.floor(this.cooldownSec / 60);
            const s = this.cooldownSec % 60;
            this.cooldownEl.textContent = `Następny darmowy obrót za ${m}m ${s < 10 ? '0' : ''}${s}s (lub zakręć teraz za 20 Coins).`;
          } else {
            this.cooldownEl.textContent = 'Darmowy obrót jest dostępny teraz.';
          }
        }
      },

      requestSpin(payToSkip) {
        if (this.spinning) return;
        const coins = this._ctx ? this._ctx.getState().coins : 0;
        if (payToSkip && coins < 20) {
          if (this._ctx) this._ctx.showToast('Potrzebujesz minimum 20 ZSA Coins na natychmiastowy obrót.', 'alert');
          return;
        }
        if (!payToSkip && this.cooldownSec > 0) {
          if (this._ctx) this._ctx.showToast('Poczekaj na darmowy obrót lub użyj 20 ZSA Coins.', 'clock');
          return;
        }

        this.spinning = true;
        this.renderButtons();
        if (this.resultEl) this.resultEl.textContent = 'Losowanie nagrody w toku...';

        if (global.ZsaBridge && global.ZsaBridge.isWebView && global.ZsaBridge.isWebView()) {
          global.ZsaBridge.send('wheel_spin', { payToSkipCooldown: payToSkip });
        } else {
          const idx = Math.floor(Math.random() * 8);
          const seg = this.segments[idx];
          setTimeout(() => {
            this.handleResult({
              success: true,
              segmentIndex: idx,
              prizeLabel: seg.label,
              message: `Wylosowano: ${seg.label}. ${seg.desc}`,
              cooldownRemainingSec: 600
            });
          }, 120);
        }
      },

      handleResult(result) {
        if (!result) {
          this.spinning = false;
          this.renderButtons();
          return;
        }
        if (result.success === false) {
          this.spinning = false;
          if (typeof result.cooldownRemainingSec === 'number') this.cooldownSec = result.cooldownRemainingSec;
          if (this.resultEl) this.resultEl.textContent = result.message || 'Nie można teraz zakręcić kołem.';
          if (this._ctx) this._ctx.showToast(result.message || 'Nie można zakręcić kołem.', 'alert');
          this.renderButtons();
          return;
        }

        const segIdx = Math.max(0, Math.min(7, Number(result.segmentIndex) || 0));
        this.animateToSegment(segIdx, () => {
          this.spinning = false;
          if (typeof result.cooldownRemainingSec === 'number') this.cooldownSec = result.cooldownRemainingSec;
          const seg = this.segments[segIdx];
          const msg = result.message || `Wylosowano: ${result.prizeLabel || seg.label}!`;
          if (this.resultEl) this.resultEl.textContent = msg;
          if (this._ctx) this._ctx.showToast(msg, 'wheel');
          if (global.ZsaBridge) global.ZsaBridge.playSound(segIdx === 2 || segIdx === 7 ? 'fail' : 'coin');
          this.renderButtons();
        });
      },

      animateToSegment(targetIndex, onDone) {
        const segCount = this.segments.length;
        const arc = (Math.PI * 2) / segCount;
        const desiredMod = ((-Math.PI / 2) - (targetIndex + 0.5) * arc) % (Math.PI * 2);
        const currentMod = ((this.angle % (Math.PI * 2)) + Math.PI * 2) % (Math.PI * 2);
        const delta = ((desiredMod - currentMod) % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2);
        const jitter = (Math.random() - 0.5) * arc * 0.45;
        const totalDelta = (Math.PI * 2 * 6) + delta + jitter;

        const startAngle = this.angle;
        const duration = 4200;
        const startTime = performance.now();
        let lastSegUnderPointer = -1;
        const easeOutQuart = (t) => 1 - Math.pow(1 - t, 4);

        const step = (now) => {
          const progress = Math.min(1, (now - startTime) / duration);
          this.angle = startAngle + totalDelta * easeOutQuart(progress);

          const norm = (((-Math.PI / 2) - this.angle) % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2);
          const curSeg = Math.floor(norm / arc);
          if (curSeg !== lastSegUnderPointer) {
            lastSegUnderPointer = curSeg;
            this.triggerPointerBounce();
          }

          this.draw();
          if (progress < 1) requestAnimationFrame(step);
          else if (onDone) onDone();
        };

        requestAnimationFrame(step);
      },

      triggerPointerBounce() {
        if (!this.pointerEl) return;
        this.pointerEl.classList.remove('bounce');
        void this.pointerEl.offsetWidth;
        this.pointerEl.classList.add('bounce');
      },

      draw() {
        if (!this.canvas) return;
        const ctx = this.canvas.getContext('2d');
        const w = this.canvas.width;
        const h = this.canvas.height;
        const cx = w / 2;
        const cy = h / 2;
        const radius = Math.min(cx, cy) - 18;
        const arc = (Math.PI * 2) / this.segments.length;

        ctx.clearRect(0, 0, w, h);

        ctx.save();
        ctx.beginPath();
        ctx.arc(cx, cy, radius + 11, 0, Math.PI * 2);
        ctx.fillStyle = '#0E131E';
        ctx.fill();
        ctx.lineWidth = 2.5;
        ctx.strokeStyle = 'rgba(255, 255, 255, 0.16)';
        ctx.stroke();
        ctx.restore();

        for (let i = 0; i < 24; i++) {
          const a = (i / 24) * Math.PI * 2;
          const lx = cx + Math.cos(a) * (radius + 5.5);
          const ly = cy + Math.sin(a) * (radius + 5.5);
          ctx.beginPath();
          ctx.arc(lx, ly, 2, 0, Math.PI * 2);
          ctx.fillStyle = (i % 2 === 0) ? '#EAB308' : 'rgba(255, 255, 255, 0.25)';
          ctx.fill();
        }

        for (let i = 0; i < this.segments.length; i++) {
          const seg = this.segments[i];
          const startA = this.angle + i * arc;
          const endA = startA + arc;

          ctx.save();
          ctx.beginPath();
          ctx.moveTo(cx, cy);
          ctx.arc(cx, cy, radius, startA, endA);
          ctx.closePath();
          ctx.fillStyle = seg.color;
          ctx.fill();
          ctx.lineWidth = 2;
          ctx.strokeStyle = '#090C13';
          ctx.stroke();

          ctx.translate(cx, cy);
          ctx.rotate(startA + arc / 2);
          ctx.textAlign = 'right';
          ctx.textBaseline = 'middle';
          ctx.fillStyle = seg.text;
          ctx.font = '700 14px "Segoe UI", sans-serif';
          ctx.fillText(seg.short, radius - 18, 0);
          ctx.restore();
        }

        ctx.save();
        ctx.beginPath();
        ctx.arc(cx, cy, 36, 0, Math.PI * 2);
        ctx.fillStyle = '#0E131E';
        ctx.fill();
        ctx.lineWidth = 3;
        ctx.strokeStyle = '#F97316';
        ctx.stroke();

        ctx.fillStyle = '#F1F5F9';
        ctx.font = '800 13px "Segoe UI", sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText('ZSA', cx, cy - 5);
        ctx.fillStyle = '#94A3B8';
        ctx.font = '700 9px "Segoe UI", sans-serif';
        ctx.fillText('9.2.0', cx, cy + 9);
        ctx.restore();
      }
    },

    // ========================================================================
    // APP 4: ZSA RADIO & SOUNDBOARD
    // ========================================================================
    radio: {
      audioCtx: null,
      masterGain: null,
      analyser: null,
      isPlaying: false,
      station: 'lofi',
      stepTimer: null,
      stepIndex: 0,
      volume: 0.45,
      rafId: null,
      _ctx: null,

      init(ctx) {
        this._ctx = ctx;
        this.canvas = document.getElementById('radio-visualizer-canvas');
        this.toggleBtn = document.getElementById('btn-radio-toggle');
        this.statusPill = document.getElementById('radio-status-pill');
        this.volSlider = document.getElementById('radio-volume-slider');
        this.volVal = document.getElementById('radio-volume-val');
        this.stationsGrid = document.getElementById('radio-stations-grid');
        this.soundboardGrid = document.getElementById('soundboard-grid');

        if (this.toggleBtn) this.toggleBtn.onclick = () => this.togglePlay();

        if (this.volSlider) {
          this.volSlider.oninput = () => {
            const pct = parseInt(this.volSlider.value, 10) || 0;
            this.volume = pct / 100;
            if (this.volVal) this.volVal.textContent = `${pct}%`;
            if (this.masterGain && this.audioCtx) {
              this.masterGain.gain.setTargetAtTime(this.volume * 0.35, this.audioCtx.currentTime, 0.03);
            }
          };
        }

        if (this.stationsGrid) {
          this.stationsGrid.addEventListener('click', (e) => {
            const card = e.target.closest('.radio-station-card');
            if (!card) return;
            const st = card.getAttribute('data-station');
            if (!st) return;
            this.station = st;
            this.stationsGrid.querySelectorAll('.radio-station-card').forEach(c => {
              c.classList.toggle('active', c.getAttribute('data-station') === st);
            });
            if (this.isPlaying) this.restartSequencer();
          });
        }

        if (this.soundboardGrid) {
          this.soundboardGrid.addEventListener('click', (e) => {
            const pad = e.target.closest('.sound-pad');
            if (!pad) return;
            const sound = pad.getAttribute('data-sound');
            if (!sound) return;
            pad.classList.add('active-pad');
            setTimeout(() => pad.classList.remove('active-pad'), 200);

            if (global.ZsaBridge) {
              global.ZsaBridge.playSound(sound);
              if (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView()) {
                this.playFallbackPadBeep(sound);
              }
            }
          });
        }

        this.ensureVisualizerIdle();
      },

      ensureAudio() {
        if (!this.audioCtx) {
          const AudioCtx = global.AudioContext || global.webkitAudioContext;
          if (!AudioCtx) return false;
          this.audioCtx = new AudioCtx();
          this.masterGain = this.audioCtx.createGain();
          this.masterGain.gain.value = this.volume * 0.35;
          this.analyser = this.audioCtx.createAnalyser();
          this.analyser.fftSize = 128;
          this.masterGain.connect(this.analyser);
          this.analyser.connect(this.audioCtx.destination);
        }
        if (this.audioCtx.state === 'suspended') this.audioCtx.resume();
        return true;
      },

      togglePlay() {
        if (this.isPlaying) this.stop();
        else this.start();
      },

      start() {
        if (!this.ensureAudio()) {
          if (this._ctx) this._ctx.showToast('WebAudio API niedostępne w tej przeglądarce.', 'alert');
          return;
        }
        this.isPlaying = true;
        this.stepIndex = 0;
        this.restartSequencer();
        this.updateUi();
        this.startVisualizerLoop();
      },

      stop() {
        this.isPlaying = false;
        if (this.stepTimer) {
          clearInterval(this.stepTimer);
          this.stepTimer = null;
        }
        this.updateUi();
      },

      restartSequencer() {
        if (this.stepTimer) clearInterval(this.stepTimer);
        this.stepIndex = 0;
        const intervalMs = this.station === 'lofi' ? 395 : (this.station === 'chiptune' ? 140 : 1200);
        this.tickSequencer();
        this.stepTimer = setInterval(() => this.tickSequencer(), intervalMs);
      },

      tickSequencer() {
        if (!this.isPlaying || !this.audioCtx || !this.masterGain) return;
        const now = this.audioCtx.currentTime;
        const step = this.stepIndex++;

        if (this.station === 'lofi') {
          const chords = [
            [220.0, 261.63, 329.63, 392.0],
            [174.61, 220.0, 261.63, 329.63],
            [146.83, 174.61, 220.0, 261.63],
            [164.81, 196.0, 246.94, 293.66]
          ];
          if (step % 8 === 0) {
            const ch = chords[Math.floor(step / 8) % chords.length];
            ch.forEach(freq => this.playTone(freq, 'triangle', now, 2.8, 0.14, 900));
          }
          if (step % 4 === 0) this.playKick(now, 0.45);
          if (step % 4 === 2) this.playNoiseHit(now, 0.08, 0.12, 1800);
          if (step % 2 === 1) this.playNoiseHit(now, 0.03, 0.04, 6000);
        } else if (this.station === 'chiptune') {
          const melody = [523.25, 659.25, 783.99, 659.25, 587.33, 698.46, 880.0, 698.46, 493.88, 587.33, 783.99, 987.77, 523.25, 0, 783.99, 659.25];
          const bass = [130.81, 130.81, 146.83, 146.83, 123.47, 123.47, 130.81, 196.0];
          const note = melody[step % melody.length];
          if (note > 0) this.playTone(note, 'square', now, 0.11, 0.11, 3200);
          if (step % 2 === 0) {
            const b = bass[Math.floor(step / 2) % bass.length];
            this.playTone(b, 'triangle', now, 0.22, 0.22, 1200);
          }
          if (step % 4 === 0) this.playKick(now, 0.35);
        } else {
          const drones = [110.0, 146.83, 164.81, 130.81];
          const chimes = [523.25, 587.33, 659.25, 783.99, 880.0, 1046.5];
          if (step % 4 === 0) {
            const d = drones[Math.floor(step / 4) % drones.length];
            this.playTone(d, 'sine', now, 4.6, 0.22, 500);
            this.playTone(d * 1.5, 'triangle', now, 4.6, 0.09, 650);
          }
          const chime = chimes[Math.floor(Math.random() * chimes.length)];
          this.playTone(chime, 'sine', now, 1.4, 0.08, 2600);
        }
      },

      playTone(freq, type, startTime, duration, peakGain, filterFreq) {
        const osc = this.audioCtx.createOscillator();
        const filter = this.audioCtx.createBiquadFilter();
        const gain = this.audioCtx.createGain();
        osc.type = type;
        osc.frequency.setValueAtTime(freq, startTime);
        filter.type = 'lowpass';
        filter.frequency.setValueAtTime(filterFreq || 2000, startTime);
        gain.gain.setValueAtTime(0.0001, startTime);
        gain.gain.linearRampToValueAtTime(peakGain, startTime + 0.02);
        gain.gain.exponentialRampToValueAtTime(0.0001, startTime + duration);
        osc.connect(filter);
        filter.connect(gain);
        gain.connect(this.masterGain);
        osc.start(startTime);
        osc.stop(startTime + duration + 0.03);
      },

      playKick(startTime, peakGain) {
        const osc = this.audioCtx.createOscillator();
        const gain = this.audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(135, startTime);
        osc.frequency.exponentialRampToValueAtTime(42, startTime + 0.14);
        gain.gain.setValueAtTime(peakGain, startTime);
        gain.gain.exponentialRampToValueAtTime(0.0001, startTime + 0.18);
        osc.connect(gain);
        gain.connect(this.masterGain);
        osc.start(startTime);
        osc.stop(startTime + 0.2);
      },

      playNoiseHit(startTime, duration, peakGain, freq) {
        const bufferSize = Math.floor(this.audioCtx.sampleRate * duration);
        const buffer = this.audioCtx.createBuffer(1, bufferSize, this.audioCtx.sampleRate);
        const data = buffer.getChannelData(0);
        for (let i = 0; i < bufferSize; i++) data[i] = Math.random() * 2 - 1;
        const src = this.audioCtx.createBufferSource();
        src.buffer = buffer;
        const filter = this.audioCtx.createBiquadFilter();
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(freq, startTime);
        const gain = this.audioCtx.createGain();
        gain.gain.setValueAtTime(peakGain, startTime);
        gain.gain.exponentialRampToValueAtTime(0.0001, startTime + duration);
        src.connect(filter);
        filter.connect(gain);
        gain.connect(this.masterGain);
        src.start(startTime);
      },

      playFallbackPadBeep(sound) {
        if (!this.ensureAudio()) return;
        const now = this.audioCtx.currentTime;
        const map = { bell: 880, alarm: 620, stamp: 140, pass: 660, coin: 1046, news_bumper: 440 };
        this.playTone(map[sound] || 520, sound === 'alarm' ? 'sawtooth' : 'triangle', now, 0.25, 0.2, 2400);
      },

      updateUi() {
        if (this.toggleBtn) {
          this.toggleBtn.innerHTML = this.isPlaying
            ? `${icon('pause', 14)} <span>Zatrzymaj Radio</span>`
            : `${icon('play', 14)} <span>Odtwarzaj Radio</span>`;
        }
        if (this.statusPill) {
          this.statusPill.textContent = this.isPlaying ? 'NA ŻYWO • GRA' : 'ZATRZYMANE';
          this.statusPill.classList.toggle('playing', this.isPlaying);
        }
      },

      ensureVisualizerIdle() {
        if (!this.rafId) this.startVisualizerLoop();
      },

      startVisualizerLoop() {
        if (!this.canvas) return;
        const ctx = this.canvas.getContext('2d');
        const render = () => {
          const w = this.canvas.width;
          const h = this.canvas.height;
          ctx.clearRect(0, 0, w, h);

          ctx.fillStyle = '#090C13';
          ctx.fillRect(0, 0, w, h);
          ctx.strokeStyle = 'rgba(255, 255, 255, 0.05)';
          ctx.lineWidth = 1;
          for (let y = 25; y < h; y += 30) {
            ctx.beginPath();
            ctx.moveTo(0, y);
            ctx.lineTo(w, y);
            ctx.stroke();
          }

          const bars = 48;
          const barW = (w - 32) / bars;
          let data = null;
          if (this.analyser && this.isPlaying) {
            data = new Uint8Array(this.analyser.frequencyBinCount);
            this.analyser.getByteFrequencyData(data);
          }

          const t = performance.now() * 0.003;
          for (let i = 0; i < bars; i++) {
            const amp = (data && this.isPlaying)
              ? (data[i] || 0) / 255
              : 0.05 + 0.035 * Math.sin(t + i * 0.35);
            const bh = Math.max(5, amp * (h - 26));
            const x = 16 + i * barW;
            const y = h - bh - 10;

            const grad = ctx.createLinearGradient(x, y, x, h - 10);
            grad.addColorStop(0, '#FB923C');
            grad.addColorStop(0.6, '#F97316');
            grad.addColorStop(1, '#334155');
            ctx.fillStyle = grad;
            ctx.fillRect(x + 2, y, Math.max(4, barW - 5), bh);
          }

          this.rafId = requestAnimationFrame(render);
        };
        if (this.rafId) cancelAnimationFrame(this.rafId);
        this.rafId = requestAnimationFrame(render);
      }
    },

    // ========================================================================
    // APP 5: mZSA LEGITYMACJA UCZNIA (3D HOLOGRAPHIC CARD — LIBRUS AWARE)
    // ========================================================================
    legitymacja: {
      _ctx: null,
      isFlipped: false,
      clockTimer: null,

      init(ctx) {
        this._ctx = ctx;
        this.stageEl = document.getElementById('id-card-stage');
        this.tiltEl = document.getElementById('id-card-tilt');
        this.flipperEl = document.getElementById('id-card-flipper');
        this.frontFaceEl = this.flipperEl ? this.flipperEl.querySelector('.id-card-front') : null;

        this.btnFlip = document.getElementById('btn-leg-flip');
        this.btnPrivacy = document.getElementById('btn-leg-privacy');
        this.btnPrivacyLabel = document.getElementById('btn-leg-privacy-label');
        this.clockEl = document.getElementById('id-live-clock');

        this.photoImgEl = document.getElementById('id-card-photo-img');
        this.photoPlaceholderEl = document.getElementById('id-photo-placeholder');
        this.statusChipEl = document.getElementById('id-status-chip');

        this.dispNameEl = document.getElementById('id-disp-name');
        this.dispSchoolEl = document.getElementById('id-disp-school');
        this.dispClassEl = document.getElementById('id-disp-class');
        this.dispNumberEl = document.getElementById('id-disp-number');
        this.dispBirthEl = document.getElementById('id-disp-birth');
        this.dispCodeEl = document.getElementById('id-disp-code');

        this.stampsGridEl = document.getElementById('id-stamps-grid');
        this.stampsCounterEl = document.getElementById('id-stamps-counter');

        this.inputName = document.getElementById('leg-input-name');
        this.inputClass = document.getElementById('leg-input-class');
        this.inputNumber = document.getElementById('leg-input-number');
        this.inputBirth = document.getElementById('leg-input-birth');
        this.inputPhoto = document.getElementById('leg-input-photo');
        this.btnUploadPhoto = document.getElementById('btn-leg-upload-photo');
        this.btnRemovePhoto = document.getElementById('btn-leg-remove-photo');
        this.btnSave = document.getElementById('btn-leg-save');

        this.bindTilt();

        if (this.btnFlip) {
          this.btnFlip.onclick = () => {
            this.isFlipped = !this.isFlipped;
            if (this.flipperEl) this.flipperEl.classList.toggle('is-flipped', this.isFlipped);
            const span = this.btnFlip.querySelector('span');
            if (span) span.textContent = this.isFlipped ? 'Pokaż awers karty' : 'Odwróć kartę';
            if (global.ZsaBridge) global.ZsaBridge.playSound('stamp');
          };
        }

        if (this.btnPrivacy) {
          this.btnPrivacy.onclick = () => {
            const prof = this.getProfile();
            prof.privacyMaskEnabled = !prof.privacyMaskEnabled;
            this.render();
            this.sendProfileUpdate(prof);
            if (this._ctx) {
              this._ctx.showToast(
                prof.privacyMaskEnabled
                  ? 'Tryb Prywatny WŁĄCZONY — dane osobowe na karcie są ukryte.'
                  : 'Tryb Prywatny WYŁĄCZONY — wyświetlono pełne dane lokalne.',
                'shield'
              );
            }
          };
        }

        if (this.btnUploadPhoto && this.inputPhoto) {
          this.btnUploadPhoto.onclick = () => this.inputPhoto.click();
          this.inputPhoto.onchange = (e) => {
            const file = e.target.files && e.target.files[0];
            if (!file) return;
            this.processPhotoFile(file);
            this.inputPhoto.value = '';
          };
        }

        if (this.btnRemovePhoto) {
          this.btnRemovePhoto.onclick = () => {
            const prof = this.getProfile();
            prof.avatarBase64 = '';
            this.render();
            this.sendProfileUpdate(prof);
            if (this._ctx) this._ctx.showToast('Usunięto lokalne zdjęcie z legitymacji.', 'trash');
          };
        }

        if (this.btnSave) this.btnSave.onclick = () => this.saveFromInputs();

        if (this.clockTimer) clearInterval(this.clockTimer);
        this.updateClock();
        this.clockTimer = setInterval(() => this.updateClock(), 1000);

        this.syncInputsFromState(true);
        this.render();
      },

      bindTilt() {
        if (!this.stageEl || !this.tiltEl) return;

        this.stageEl.addEventListener('mousemove', (e) => {
          const rect = this.stageEl.getBoundingClientRect();
          if (!rect.width || !rect.height) return;
          const x = (e.clientX - rect.left) / rect.width;
          const y = (e.clientY - rect.top) / rect.height;
          const rotY = (x - 0.5) * 18;
          const rotX = (0.5 - y) * 15;
          const angle = Math.round(115 + (x - 0.5) * 90 + (y - 0.5) * 40);

          this.tiltEl.style.transform = `perspective(1000px) rotateX(${rotX.toFixed(2)}deg) rotateY(${rotY.toFixed(2)}deg) scale3d(1.015, 1.015, 1.015)`;
          this.tiltEl.style.setProperty('--holo-x', `${Math.round(x * 100)}%`);
          this.tiltEl.style.setProperty('--holo-y', `${Math.round(y * 100)}%`);
          this.tiltEl.style.setProperty('--holo-angle', `${angle}deg`);
          this.tiltEl.classList.add('is-tilting');
        });

        this.stageEl.addEventListener('mouseleave', () => {
          this.tiltEl.style.transform = 'perspective(1000px) rotateX(0deg) rotateY(0deg) scale3d(1, 1, 1)';
          this.tiltEl.style.setProperty('--holo-x', '50%');
          this.tiltEl.style.setProperty('--holo-y', '50%');
          this.tiltEl.style.setProperty('--holo-angle', '125deg');
          this.tiltEl.classList.remove('is-tilting');
        });
      },

      getProfile() {
        const st = this._ctx ? this._ctx.getState() : {};
        if (!st.legitymacja) {
          st.legitymacja = {
            fullName: '',
            className: '',
            schoolName: 'Akademickie Technikum MANS w Łomży',
            cardNumber: 'ZSA/2026/NOWY',
            birthDateText: '—',
            studentIdCode: 'ZSA-MANS-000',
            privacyMaskEnabled: true,
            avatarBase64: ''
          };
        }
        return st.legitymacja;
      },

      resolveDisplayClass(st, prof) {
        const isConnected = Boolean(st.librus && st.librus.isConnected);
        if (isConnected) {
          return (st.librus && st.librus.className) || prof.className || 'Brak klasy — połącz Librus';
        }
        if (prof.className && prof.className !== '3B AT Prog') {
          return prof.className;
        }
        return 'Brak klasy — połącz Librus';
      },

      syncState() {
        this.syncInputsFromState(false);
        this.render();
      },

      syncInputsFromState(force) {
        const st = this._ctx ? this._ctx.getState() : {};
        const prof = this.getProfile();
        const active = document.activeElement;

        if (this.inputName && (force || active !== this.inputName)) {
          this.inputName.value = prof.fullName || (st.librus && st.librus.studentDisplayName) || st.userName || 'Uczeń ZSA';
        }
        if (this.inputClass && (force || active !== this.inputClass)) {
          const isConnected = Boolean(st.librus && st.librus.isConnected);
          this.inputClass.value = isConnected ? ((st.librus && st.librus.className) || prof.className || '') : (prof.className || '');
        }
        if (this.inputNumber && (force || active !== this.inputNumber)) {
          this.inputNumber.value = prof.cardNumber || 'ZSA/2026/NOWY';
        }
        if (this.inputBirth && (force || active !== this.inputBirth)) {
          this.inputBirth.value = prof.birthDateText || '—';
        }
      },

      saveFromInputs() {
        const prof = this.getProfile();
        if (this.inputName) prof.fullName = this.inputName.value.trim() || 'Uczeń ZSA';
        if (this.inputClass) prof.className = this.inputClass.value.trim();
        if (this.inputNumber) prof.cardNumber = this.inputNumber.value.trim() || 'ZSA/2026/NOWY';
        if (this.inputBirth) prof.birthDateText = this.inputBirth.value.trim() || '—';

        this.render();
        this.sendProfileUpdate(prof);
        if (global.ZsaBridge) global.ZsaBridge.playSound('stamp');
        if (this._ctx) this._ctx.showToast('Zapisano lokalny profil mZSA Legitymacji.', 'check');
      },

      processPhotoFile(file) {
        if (!file.type || !file.type.startsWith('image/')) {
          if (this._ctx) this._ctx.showToast('Wybierz prawidłowy plik graficzny (JPG, PNG, WEBP).', 'alert');
          return;
        }
        const reader = new FileReader();
        reader.onload = (ev) => {
          const img = new Image();
          img.onload = () => {
            const targetW = 160;
            const targetH = 200;
            const canvas = document.createElement('canvas');
            canvas.width = targetW;
            canvas.height = targetH;
            const ctx = canvas.getContext('2d');

            const srcRatio = img.width / img.height;
            const dstRatio = targetW / targetH;
            let sx = 0, sy = 0, sw = img.width, sh = img.height;
            if (srcRatio > dstRatio) {
              sw = img.height * dstRatio;
              sx = (img.width - sw) / 2;
            } else {
              sh = img.width / dstRatio;
              sy = (img.height - sh) / 2;
            }

            ctx.fillStyle = '#0F172A';
            ctx.fillRect(0, 0, targetW, targetH);
            ctx.drawImage(img, sx, sy, sw, sh, 0, 0, targetW, targetH);

            const dataUrl = canvas.toDataURL('image/jpeg', 0.85);
            const prof = this.getProfile();
            prof.avatarBase64 = dataUrl;
            this.render();
            this.sendProfileUpdate(prof);
            if (global.ZsaBridge) global.ZsaBridge.playSound('pass');
            if (this._ctx) this._ctx.showToast('Zdjęcie przycięto (160×200) i zapisano lokalnie.', 'user');
          };
          img.onerror = () => {
            if (this._ctx) this._ctx.showToast('Nie udało się odczytać wybranego zdjęcia.', 'alert');
          };
          img.src = ev.target.result;
        };
        reader.readAsDataURL(file);
      },

      sendProfileUpdate(prof) {
        if (!global.ZsaBridge) return;
        global.ZsaBridge.send('legitymacja_update', {
          fullName: prof.fullName || '',
          className: prof.className || '',
          schoolName: prof.schoolName || 'Akademickie Technikum MANS w Łomży',
          cardNumber: prof.cardNumber || 'ZSA/2026/NOWY',
          birthDateText: prof.birthDateText || '—',
          studentIdCode: prof.studentIdCode || 'ZSA-MANS-000',
          privacyMaskEnabled: Boolean(prof.privacyMaskEnabled),
          avatarBase64: prof.avatarBase64 || ''
        });
      },

      updateClock() {
        if (!this.clockEl) return;
        const now = new Date();
        const pad = (n) => (n < 10 ? '0' + n : String(n));
        const str = `${pad(now.getDate())}.${pad(now.getMonth() + 1)}.${now.getFullYear()} ${pad(now.getHours())}:${pad(now.getMinutes())}:${pad(now.getSeconds())}`;
        this.clockEl.textContent = `Stan na: ${str}`;
      },

      computeStamps(st) {
        const ach = Array.isArray(st.achievements) ? st.achievements : [];
        const contracts = Array.isArray(st.signedContracts) ? st.signedContracts : [];
        const games = Array.isArray(st.ownedGames) ? st.ownedGames : [];
        const gs = st.guardianStats || {};
        const rq = st.redemptionQuest || {};
        const isConnected = Boolean(st.librus && st.librus.isConnected);
        const classLabel = isConnected && st.librus.className ? `Klasa ${st.librus.className}` : 'Połączono Librus';

        return [
          { id: 'librus_class', label: classLabel, icon: 'graduation', unlocked: isConnected },
          { id: 'room603', label: 'Przetrwał Salę 603', icon: 'shield', unlocked: (st.points >= 60) || contracts.length > 0 || ach.includes('redemption_hero') },
          { id: 'inf03', label: 'Zdał INF.03', icon: 'check-circle', unlocked: ach.includes('first_exam') || ach.includes('exam_master') || Boolean(rq.examPassed) },
          { id: 'clean_code', label: 'Czysty Kod bez AI', icon: 'code', unlocked: (st.violationStrikes === 0 && (st.points >= 50)) || ach.includes('high_rank') },
          { id: 'vip', label: 'ZSA Premium VIP', icon: 'crown', unlocked: Boolean(st.isPremium) || ach.includes('vip_member') },
          { id: 'usb', label: 'Ambasador USB', icon: 'usb', unlocked: ach.includes('ambasador_usb') || (gs.usbSharesCreated > 0) },
          { id: 'contracts', label: 'Weteran Kontraktów', icon: 'pen', unlocked: contracts.length > 0 || ach.includes('contract_signed') },
          { id: 'games', label: 'Mistrz Gier ZSA', icon: 'games', unlocked: ach.includes('gamer') || ach.includes('all_games') || games.length >= 3 }
        ];
      },

      render() {
        const st = this._ctx ? this._ctx.getState() : {};
        const prof = this.getProfile();
        const masked = Boolean(prof.privacyMaskEnabled);

        if (this.frontFaceEl) this.frontFaceEl.classList.toggle('is-privacy-masked', masked);
        if (this.btnPrivacy) this.btnPrivacy.classList.toggle('privacy-active', masked);
        if (this.btnPrivacyLabel) {
          this.btnPrivacyLabel.textContent = masked ? 'Tryb Prywatny: WŁĄCZONY' : 'Tryb Prywatny: WYŁĄCZONY';
        }

        const displayName = prof.fullName || (st.librus && st.librus.studentDisplayName) || st.userName || 'Uczeń ZSA';
        const displaySchool = prof.schoolName || (st.librus && st.librus.schoolName) || 'Akademickie Technikum MANS w Łomży';
        const displayClass = this.resolveDisplayClass(st, prof);
        const displayNum = prof.cardNumber || 'ZSA/2026/NOWY';
        const displayBirth = prof.birthDateText || '—';
        const displayCode = prof.studentIdCode || 'ZSA-MANS-000';

        if (this.dispNameEl) this.dispNameEl.textContent = masked ? '•••••••• ••••••••' : displayName;
        if (this.dispSchoolEl) this.dispSchoolEl.textContent = displaySchool;
        if (this.dispClassEl) this.dispClassEl.textContent = displayClass;
        if (this.dispNumberEl) this.dispNumberEl.textContent = masked ? 'ZSA/••••/••' : displayNum;
        if (this.dispBirthEl) this.dispBirthEl.textContent = masked ? '••.••.••••' : displayBirth;
        if (this.dispCodeEl) this.dispCodeEl.textContent = masked ? '••-MANS-•••' : displayCode;

        if (this.photoImgEl && this.photoPlaceholderEl) {
          if (prof.avatarBase64 && prof.avatarBase64.startsWith('data:image/')) {
            this.photoImgEl.src = prof.avatarBase64;
            this.photoImgEl.style.display = 'block';
            this.photoPlaceholderEl.style.display = 'none';
          } else {
            this.photoImgEl.style.display = 'none';
            this.photoPlaceholderEl.style.display = 'block';
          }
        }

        if (this.statusChipEl) {
          this.statusChipEl.classList.remove('active-student', 'vip-student', 'contract-zone');
          if (st.contractLockActive) {
            this.statusChipEl.textContent = 'STREFA KONTRAKTU';
            this.statusChipEl.classList.add('contract-zone');
          } else if (st.isPremium) {
            this.statusChipEl.textContent = 'VIP PREMIUM';
            this.statusChipEl.classList.add('vip-student');
          } else {
            this.statusChipEl.textContent = 'AKTYWNY UCZEŃ';
            this.statusChipEl.classList.add('active-student');
          }
        }

        const stamps = this.computeStamps(st);
        const unlockedCount = stamps.filter(s => s.unlocked).length;
        if (this.stampsCounterEl) {
          this.stampsCounterEl.textContent = `Pieczęcie: ${unlockedCount} / ${stamps.length}`;
        }
        if (this.stampsGridEl) {
          this.stampsGridEl.innerHTML = stamps.map(s => `
            <div class="id-stamp-slot ${s.unlocked ? 'unlocked' : 'locked'}" title="${escapeHtml(s.label)}">
              <div class="id-stamp-seal">
                ${icon(s.unlocked ? s.icon : 'lock', 15)}
                <span class="id-stamp-date">30 WRZ</span>
              </div>
              <div class="id-stamp-name">${escapeHtml(s.label)}</div>
            </div>
          `).join('');
        }
      }
    },

    // ========================================================================
    // APP 6: LIBRUS-GATED PLAN LEKCJI & TERMINARZ SPRAWDZIANÓW
    // ========================================================================
    plan: {
      _ctx: null,
      liveTimer: null,
      librusMsgIdx: 0,
      selectedCellKey: '1-5',
      activeSubTab: 'timetable', // 'timetable' | 'terminarz'
      terminarzFilter: 'all', // 'all' | 'Sprawdzian' | 'Kartkówka' | 'Zadanie' | 'done'

      bellSlots: [
        { slot: 1, start: '08:00', end: '08:45' },
        { slot: 2, start: '08:55', end: '09:40' },
        { slot: 3, start: '09:50', end: '10:35' },
        { slot: 4, start: '10:45', end: '11:30' },
        { slot: 5, start: '11:50', end: '12:35' },
        { slot: 6, start: '12:40', end: '13:25' },
        { slot: 7, start: '13:30', end: '14:15' },
        { slot: 8, start: '14:20', end: '15:05' },
        { slot: 9, start: '15:10', end: '15:55' },
        { slot: 10, start: '16:00', end: '16:45' }
      ],

      demoScheduleFallback: {
        1: {
          1: { subject: 'Pracownia Programowania Aplikacji Desktopowych', room: 's. 606' },
          2: { subject: 'Język hiszpański', room: 's. 306' },
          3: { subject: 'Zajęcia z wychowawcą', room: 's. 104' },
          4: { subject: 'Wychowanie fizyczne', room: 's. H3' },
          5: { subject: 'Zajęcia z wychowawcą', room: 's. 603', isSubstitution: true, note: 'Zastępstwo • Mister E. — Strefa Najwyższego Rygoru!' },
          6: { subject: 'Matematyka', room: 's. 100' },
          7: { subject: 'Język polski', room: 's. 505' },
          8: { subject: 'Matematyka', room: 's. 100' },
          9: { subject: 'Pracownia systemów baz danych', room: 's. 308' },
          10: { subject: 'Pracownia Programowania Aplikacji Internetowych', room: 's. 606' }
        },
        2: {
          1: { subject: 'Programowanie zaawansowane aplikacji webowych', room: 's. 606' },
          2: { subject: 'Programowanie aplikacji mobilnych', room: 's. 606' },
          3: { subject: 'Edukacja Obywatelska', room: 's. B1' },
          4: { subject: 'Pracownia Programowania Aplikacji Internetowych', room: 's. 606' },
          5: { subject: 'Programowanie aplikacji desktopowych', room: 's. 606' }
        },
        3: {
          3: { subject: 'Język angielski', room: 's. C06' },
          4: { subject: 'Język angielski', room: 's. C06' },
          5: { subject: 'Język polski', room: 's. 505' },
          6: { subject: 'Fizyka', room: 's. D1' },
          7: { subject: 'Pracownia systemów baz danych', room: 's. 308' }
        },
        4: {
          1: { subject: 'Chemia', room: 's. Lab5' },
          2: { subject: 'Informatyka rozszerzona', room: 's. 308' },
          3: { subject: 'Geografia', room: 's. 207' },
          4: { subject: 'Pracownia Programowania Aplikacji Internetowych', room: 's. 606' },
          5: { subject: 'Matematyka', room: 's. 100' },
          6: { subject: 'Informatyka', room: 's. 600' }
        },
        5: {
          1: { subject: 'Pracownia Programowania Aplikacji Webowych', room: 's. 509' },
          2: { subject: 'Pracownia Programowania Aplikacji Mobilnych', room: 's. 509' },
          3: { subject: 'Historia', room: 's. Hist' },
          4: { subject: 'Wychowanie fizyczne', room: 's. H2' },
          5: { subject: 'Język polski', room: 's. 505' },
          6: { subject: 'Matematyka', room: 's. 100' },
          7: { subject: 'Wychowanie fizyczne', room: 's. H2' },
          8: { subject: 'Biologia', room: 's. 504' },
          9: { subject: 'Język angielski zawodowy', room: 's. 502' }
        }
      },

      dayNames: { 1: 'Poniedziałek', 2: 'Wtorek', 3: 'Środa', 4: 'Czwartek', 5: 'Piątek' },

      roomLore: {
        's. 603': {
          floor: 'VI piętro • Strefa Zamknięta',
          threat: 'RYGOR: 999% (EKSTREMALNY)',
          threatLevel: 'danger',
          title: 'SALA 603 — Strefa Najwyższego Rygoru Mister E. & Tajne Akta Kultu Agenta P.',
          desc: 'Legendarna sala o zerowej tolerancji dla szeptu (0.0 dB) i nieautoryzowanych kart w przeglądarce. Po 16:45 zza drzwi dobiega tajemniczy bursztynowy blask, a według świadków widywany jest tu zakapturzony Agent P. układający rytualne kręgi z kabli RJ-45 i zapytań SELECT *.'
        },
        's. 606': {
          floor: 'VI piętro • Pracownia Programowania',
          threat: 'RYGOR: KODERSKI (HIGH-FPS)',
          threatLevel: 'orange',
          title: 'SALA 606 — Główny Bastion Programistów AT MANS',
          desc: 'Tutaj powstają aplikacje desktopowe, webowe i mobilne. W powietrzu unosi się zapach kompilowanego C#, gorących wentylatorów i kawy z automatu. ZSA Guardian ma tu ustawioną maksymalną czułość na słowo „ChatGPT”.'
        },
        's. 509': {
          floor: 'V piętro • Pracownia Web & Mobile',
          threat: 'RYGOR: PIĄTKOWY SPRINT',
          threatLevel: 'orange',
          title: 'SALA 509 — Piątkowe Laboratorium Webowe i Mobilne',
          desc: 'Piątkowy poranek zaczyna się tu od npm install i emulatora Androida, który zużywa 98% pamięci RAM całej szkoły.'
        },
        's. 308': {
          floor: 'III piętro • Skarbiec Baz Danych',
          threat: 'RYGOR: BRAK WHERE = ALARM',
          threatLevel: 'info',
          title: 'SALA 308 — Skarbiec SQL i Informatyki Rozszerzonej',
          desc: 'Sanktuarium baz danych MySQL i kluczy obcych. Kto wykona DELETE FROM bez klauzuli WHERE, natychmiast słyszy syrenę ZSA Guardian.'
        },
        's. 600': {
          floor: 'VI piętro • Pracownia Informatyczna',
          threat: 'RYGOR: STANDARDOWY',
          threatLevel: 'normal',
          title: 'SALA 600 — Sala Algorytmów i Złożoności',
          desc: 'Sąsiadka legendarnej 603 i 606. Stąd najlepiej słychać, czy na korytarzu VI piętra pojawił się już Mister E. z dziennikiem.'
        },
        's. 100': {
          floor: 'I piętro • Centrum Matematyki',
          threat: 'RYGOR: CAŁKOWITY',
          threatLevel: 'info',
          title: 'SALA 100 — Arena Matematyki Rozszerzonej',
          desc: 'Miejsce, w którym delta zawsze jest ujemna dokładnie wtedy, gdy zostały 3 minuty do dzwonka.'
        },
        's. 505': {
          floor: 'V piętro • Humanistyka MANS',
          threat: 'RYGOR: LITERACKI',
          threatLevel: 'normal',
          title: 'SALA 505 — Gabinet Języka Polskiego',
          desc: 'Strefa, w której „Lalka” i „Pan Tadeusz” spotykają się z uczniami próbującymi zinterpretować motyw samotności programisty.'
        },
        's. Lab5': {
          floor: 'Strefa Laboratoryjna',
          threat: 'RYGOR: REAKTYWNY',
          threatLevel: 'orange',
          title: 'SALA Lab5 — Laboratorium Chemiczne AT MANS',
          desc: 'Probówki, wzory stechiometryczne i ostrzeżenie: nie mieszać kwasów z energetykiem ze sklepiku.'
        }
      },

      librusSimMessages: [
        'LIBRUS (SYMULACJA): Zastępstwo przeniesione do sali 603! Mister E. sprawdzi zeszyty, obecność i wszystkie otwarte karty w przeglądarce!',
        'LIBRUS (SYMULACJA): Agent P. zarezerwował pracownię 603 po godzinie 16:45. Prosimy o opuszczenie VI piętra w ciszy.',
        'LIBRUS (SYMULACJA): Nowy sprawdzian dopisany w Terminarzu: Zapytania JOIN i podzapytania SQL (s. 308)!',
        'LIBRUS (SYMULACJA): Uwaga! Kto uruchomił Poki.com na 3. lekcji, proszony jest o podpisanie Kontraktu ZSA.'
      ],

      init(ctx) {
        this._ctx = ctx;

        this.dayButtons = document.getElementById('indeks-days');
        this.dayList = document.getElementById('indeks-day-list');
        this.weekPanel = document.getElementById('indeks-week');
        this.roomPlaque = document.getElementById('indeks-room');
        this.planMode = document.getElementById('indeks-plan-mode');
        this.selectedDay = null;
        this.dayButtons.addEventListener('click', event => {
          const button = event.target.closest('button[data-day]');
          if (!button) return;
          this.selectedDay = Number(button.dataset.day);
          this.updateLiveStatus();
        });
        this.planMode.addEventListener('click', event => {
          const button = event.target.closest('button[data-layout]');
          if (!button) return;
          const week = button.dataset.layout === 'week';
          this.weekPanel.hidden = !week;
          this.dayList.hidden = week;
          this.dayButtons.hidden = week;
          this.planMode.querySelectorAll('button').forEach(item => item.setAttribute('aria-pressed', String(item === button)));
          if (week) this.renderTable();
          this.updateLiveStatus();
        });
        this.dayList.addEventListener('click', event => {
          const prepBtn = event.target.closest('.indeks-zas-prep-chip');
          if (prepBtn) {
            event.stopPropagation();
            this.triggerZasStudyPrep({
              subject: prepBtn.getAttribute('data-subject') || 'INF.03',
              type: prepBtn.getAttribute('data-type') || 'Sprawdzian',
              topic: prepBtn.getAttribute('data-topic') || '',
              dateIso: prepBtn.getAttribute('data-date') || '',
              room: prepBtn.getAttribute('data-room') || ''
            });
            return;
          }
          const row = event.target.closest('[data-slot]');
          if (!row) return;
          const cell = this.tbodyEl.querySelector('[data-day="' + row.dataset.day + '"][data-slot="' + row.dataset.slot + '"]');
          cell?.click();
          document.getElementById('room-lore-card')?.scrollIntoView({block: 'nearest'});
        });

        this.unlinkedCardEl = document.getElementById('plan-unlinked-card');
        this.connectedWorkspaceEl = document.getElementById('plan-connected-workspace');
        this.btnUnlinkedLibrus = document.getElementById('btn-unlinked-librus');
        this.btnUnlinkedDemo = document.getElementById('btn-unlinked-demo');

        this.classBadgeEl = document.getElementById('plan-class-badge');
        this.modePillEl = document.getElementById('plan-mode-pill');
        this.syncedAtEl = document.getElementById('plan-synced-at');
        this.btnRefreshLibrus = document.getElementById('btn-refresh-librus');
        this.btnDisconnectLibrus = document.getElementById('btn-disconnect-librus');
        this.btnFakeLibrus = document.getElementById('btn-fake-librus');

        this.btnSubTimetable = document.getElementById('btn-subtab-timetable');
        this.btnSubTerminarz = document.getElementById('btn-subtab-terminarz');
        this.subTerminarzLabel = document.getElementById('subtab-terminarz-label');
        this.subviewTimetable = document.getElementById('plan-subview-timetable');
        this.subviewTerminarz = document.getElementById('plan-subview-terminarz');

        this.liveBannerEl = document.getElementById('plan-live-banner');
        this.liveStateLabelEl = document.getElementById('plan-live-state-label');
        this.liveTitleEl = document.getElementById('plan-live-title');
        this.liveSubEl = document.getElementById('plan-live-sub');
        this.room603BadgeEl = document.getElementById('plan-room603-badge');
        this.countdownLabelEl = document.getElementById('plan-countdown-label');
        this.countdownValEl = document.getElementById('plan-countdown-val');

        this.simBannerEl = document.getElementById('librus-sim-banner');
        this.simTextEl = document.getElementById('librus-sim-text');
        this.btnCloseSim = document.getElementById('btn-close-librus-sim');

        this.timetableHeadingEl = document.getElementById('timetable-heading');
        this.tableEl = document.getElementById('plan-timetable');
        this.tbodyEl = document.getElementById('plan-timetable-body');

        this.loreCardEl = document.getElementById('room-lore-card');
        this.loreBadgeEl = document.getElementById('room-lore-badge');
        this.loreTitleEl = document.getElementById('room-lore-title');
        this.loreMetaEl = document.getElementById('room-lore-meta');
        this.loreThreatEl = document.getElementById('room-lore-threat');
        this.loreDescEl = document.getElementById('room-lore-desc');

        this.terminarzFiltersEl = document.getElementById('terminarz-filters');
        this.btnToggleTermForm = document.getElementById('btn-toggle-terminarz-form');
        this.btnCancelTermForm = document.getElementById('btn-cancel-terminarz-form');
        this.termFormEl = document.getElementById('terminarz-add-form');
        this.termInputDate = document.getElementById('term-input-date');
        this.termInputType = document.getElementById('term-input-type');
        this.termInputSubject = document.getElementById('term-input-subject');
        this.termInputRoom = document.getElementById('term-input-room');
        this.termInputTopic = document.getElementById('term-input-topic');
        this.termListEl = document.getElementById('terminarz-cards-list');

        this.hellBannerEl = document.getElementById('plan-hell-banner');
        this.hellTitleEl = document.getElementById('plan-hell-title');
        this.hellReasonEl = document.getElementById('plan-hell-reason');
        this.hellTimerEl = document.getElementById('plan-hell-timer');
        this.btnHellGetUltra = document.getElementById('btn-hell-get-ultra');

        if (this.btnHellGetUltra) {
          this.btnHellGetUltra.onclick = () => {
            if (this._ctx && typeof this._ctx.switchTab === 'function') {
              this._ctx.switchTab('market');
            }
          };
        }

        if (this.btnUnlinkedLibrus) {
          this.btnUnlinkedLibrus.onclick = () => this.openLibrusPortal();
        }
        if (this.btnRefreshLibrus) {
          this.btnRefreshLibrus.onclick = () => this.openLibrusPortal();
        }
        if (this.btnUnlinkedDemo) {
          this.btnUnlinkedDemo.onclick = () => this.connectDemoPlan();
        }
        if (this.btnDisconnectLibrus) {
          this.btnDisconnectLibrus.onclick = () => this.disconnectLibrus();
        }

        if (this.btnSubTimetable) {
          this.btnSubTimetable.onclick = () => this.setSubTab('timetable', false);
        }
        if (this.btnSubTerminarz) {
          this.btnSubTerminarz.onclick = () => this.setSubTab('terminarz', false);
        }

        if (this.btnFakeLibrus) {
          this.btnFakeLibrus.onclick = () => {
            const msg = this.librusSimMessages[this.librusMsgIdx % this.librusSimMessages.length];
            this.librusMsgIdx++;
            if (this.simTextEl) this.simTextEl.textContent = msg;
            if (this.simBannerEl) this.simBannerEl.style.display = 'flex';
            if (this._ctx) this._ctx.showToast(msg, 'bell');
            if (global.ZsaBridge) {
              global.ZsaBridge.playSound('bell');
              global.ZsaBridge.send('trigger_demo', { action: 'fake_librus' });
            }
          };
        }

        if (this.btnCloseSim && this.simBannerEl) {
          this.btnCloseSim.onclick = () => {
            this.simBannerEl.style.display = 'none';
          };
        }

        if (this.terminarzFiltersEl) {
          this.terminarzFiltersEl.addEventListener('click', (e) => {
            const btn = e.target.closest('.filter-pill');
            if (!btn) return;
            this.terminarzFilter = btn.getAttribute('data-filter') || 'all';
            this.terminarzFiltersEl.querySelectorAll('.filter-pill').forEach(p => {
              p.classList.toggle('active', p === btn);
            });
            this.renderTerminarz();
          });
        }

        if (this.btnToggleTermForm && this.termFormEl) {
          this.btnToggleTermForm.onclick = () => {
            const show = this.termFormEl.style.display === 'none';
            this.termFormEl.style.display = show ? 'block' : 'none';
            if (show && this.termInputDate && !this.termInputDate.value) {
              const d = new Date();
              d.setDate(d.getDate() + 2);
              this.termInputDate.value = d.toISOString().slice(0, 10);
            }
          };
        }

        if (this.btnCancelTermForm && this.termFormEl) {
          this.btnCancelTermForm.onclick = () => {
            this.termFormEl.style.display = 'none';
          };
        }

        if (this.termFormEl) {
          this.termFormEl.onsubmit = (e) => {
            e.preventDefault();
            this.submitNewTerminarzItem();
          };
        }

        this.renderAll();
        if (this.liveTimer) clearInterval(this.liveTimer);
        this.liveTimer = setInterval(() => {
          const st = this._ctx ? this._ctx.getState() : {};
          this.updateHellScheduleBanner();
          if (st.librus && st.librus.isConnected) {
            this.updateLiveStatus();
          }
        }, 1000);
      },

      updateHellScheduleBanner() {
        const st = this._ctx ? this._ctx.getState() : {};
        const hs = st.hellSchedule;
        const isActive = Boolean(hs && hs.active);

        if (this.hellBannerEl) {
          this.hellBannerEl.style.display = isActive ? 'flex' : 'none';
        }
        if (!isActive) return;

        const subj = hs.dislikedSubject || 'Matematyka';
        if (this.hellTitleEl) {
          this.hellTitleEl.textContent = `Twój plan został zastąpiony przedmiotem: ${subj} (20 lekcji/dzień!)`;
        }
        if (this.hellReasonEl) {
          this.hellReasonEl.textContent = hs.reasonText
            ? `Powód z ankiety: „${hs.reasonText}”`
            : 'Ankieta ZSA zatwierdzona przez Radę Pedagogiczną.';
        }
        if (this.hellTimerEl) {
          if (hs.expiresAt) {
            const diffSec = Math.max(0, Math.floor((new Date(hs.expiresAt).getTime() - Date.now()) / 1000));
            this.hellTimerEl.textContent = this.formatSec(diffSec);
          } else {
            this.hellTimerEl.textContent = 'AKTYWNY';
          }
        }
      },

      openLibrusPortal() {
        if (global.ZsaBridge) global.ZsaBridge.send('open_app', { app: 'librus' });
        if (this._ctx) this._ctx.showToast('Otwieram oficjalny portal.librus.pl w bezpiecznym oknie WebView2.', 'external-link');
      },

      connectDemoPlan() {
        if (global.ZsaBridge) global.ZsaBridge.send('librus_connect_demo', {});
        if (global.ZsaBridge && (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView())) {
          const st = this._ctx ? this._ctx.getState() : null;
          if (st) {
            st.librus = {
              isConnected: true,
              isDemoMode: true,
              className: 'AT MANS',
              studentDisplayName: st.userName || 'Uczeń ZSA',
              schoolName: 'Akademickie Technikum MANS w Łomży',
              syncedAt: new Date().toISOString()
            };
            if (!Array.isArray(st.terminarz) || st.terminarz.length === 0) {
              st.terminarz = this.buildBrowserDemoTerminarz();
            }
            if (this._ctx.onLocalStateMutated) this._ctx.onLocalStateMutated();
          }
        }
        if (this._ctx) this._ctx.showToast('Wczytano plan demonstracyjny AT MANS oraz przykładowy Terminarz.', 'sparkles');
      },

      disconnectLibrus() {
        if (global.ZsaBridge) global.ZsaBridge.send('librus_disconnect', {});
        if (global.ZsaBridge && (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView())) {
          const st = this._ctx ? this._ctx.getState() : null;
          if (st) {
            st.librus = {
              isConnected: false,
              isDemoMode: false,
              className: '',
              studentDisplayName: '',
              schoolName: 'Akademickie Technikum MANS w Łomży',
              syncedAt: null
            };
            st.weeklySchedule = [];
            st.terminarz = [];
            if (this._ctx.onLocalStateMutated) this._ctx.onLocalStateMutated();
          }
        }
        if (this._ctx) this._ctx.showToast('Odłączono Librus Synergia i wyczyszczono przypisanie klasy.', 'shield');
      },

      buildBrowserDemoTerminarz() {
        const makeDate = (offset) => {
          const d = new Date();
          d.setDate(d.getDate() + offset);
          const jsDay = d.getDay();
          const dayKey = jsDay >= 1 && jsDay <= 5 ? String(jsDay) : '1';
          return { iso: d.toISOString().slice(0, 10), dayKey };
        };
        const d0 = makeDate(0);
        const d1 = makeDate(1);
        const d3 = makeDate(3);
        const d5 = makeDate(5);
        return [
          { id: 'demo_1', dateIso: d0.iso, dayKey: '1', type: 'Sprawdzian', subject: 'Matematyka', topic: 'Funkcja kwadratowa i nierówności wielomianowe', room: 's. 100', fromLibrus: true, isDone: false },
          { id: 'demo_2', dateIso: d1.iso, dayKey: '3', type: 'Kartkówka', subject: 'Pracownia systemów baz danych', topic: 'INNER JOIN, LEFT JOIN i agregacje GROUP BY', room: 's. 308', fromLibrus: true, isDone: false },
          { id: 'demo_3', dateIso: d3.iso, dayKey: '4', type: 'Sprawdzian', subject: 'Chemia', topic: 'Kwasy, zasady i reakcje zobojętniania', room: 's. Lab5', fromLibrus: true, isDone: false },
          { id: 'demo_4', dateIso: d5.iso, dayKey: '2', type: 'Zadanie', subject: 'Pracownia Programowania Aplikacji Internetowych', topic: 'Formularz PHP + walidacja JS pod arkusz INF.03', room: 's. 606', fromLibrus: true, isDone: false }
        ];
      },

      setSubTab(sub, silentNav) {
        this.activeSubTab = (sub === 'terminarz') ? 'terminarz' : 'timetable';
        if (this.btnSubTimetable) this.btnSubTimetable.classList.toggle('active', this.activeSubTab === 'timetable');
        if (this.btnSubTerminarz) this.btnSubTerminarz.classList.toggle('active', this.activeSubTab === 'terminarz');
        if (this.subviewTimetable) this.subviewTimetable.style.display = this.activeSubTab === 'timetable' ? 'block' : 'none';
        if (this.subviewTerminarz) this.subviewTerminarz.style.display = this.activeSubTab === 'terminarz' ? 'block' : 'none';

        if (!silentNav && this._ctx && typeof this._ctx.syncPlanSubTabNav === 'function') {
          this._ctx.syncPlanSubTabNav(this.activeSubTab);
        }
      },

      syncState() {
        this.renderAll();
      },

      getScheduleMap() {
        const st = this._ctx ? this._ctx.getState() : {};
        const ws = (st.librus && Array.isArray(st.librus.weeklySchedule) && st.librus.weeklySchedule.length > 0)
          ? st.librus.weeklySchedule
          : st.weeklySchedule;

        if (Array.isArray(ws) && ws.length > 0) {
          const map = { 1: {}, 2: {}, 3: {}, 4: {}, 5: {} };
          let foundAny = false;
          ws.forEach((dayObj, idx) => {
            const dayNum = Number(dayObj.dayOfWeek || dayObj.dayIndex || (idx + 1));
            if (dayNum >= 1 && dayNum <= 5 && Array.isArray(dayObj.lessons)) {
              dayObj.lessons.forEach(l => {
                const slot = Number(l.lessonNumber || l.slot || l.index);
                if (slot >= 1 && slot <= 10) {
                  map[dayNum][slot] = {
                    subject: l.subject || l.name || '',
                    room: l.room || '',
                    start: l.startTime || undefined, end: l.endTime || undefined,
                    isSubstitution: Boolean(l.isSubstitution),
                    note: l.note || ''
                  };
                  foundAny = true;
                }
              });
            }
          });
          if (foundAny) return map;
        }
        return st.librus?.isDemoMode ? this.demoScheduleFallback : { 1:{}, 2:{}, 3:{}, 4:{}, 5:{} };
      },

      normalizeStr(str) {
        return String(str || '')
          .toLowerCase()
          .normalize('NFD')
          .replace(/[\u0300-\u036f]/g, '')
          .trim();
      },

      subjectsMatch(lessonSubj, termSubj) {
        const a = this.normalizeStr(lessonSubj);
        const b = this.normalizeStr(termSubj);
        if (!a || !b) return false;
        if (a === b || a.includes(b) || b.includes(a)) return true;

        const aliases = [
          ['bazy danych', 'baz danych', 'sql'],
          ['inf.03', 'programowania aplikacji', 'informatyka'],
          ['polski', 'jezyk polski'],
          ['angielski', 'jezyk angielski'],
          ['hiszpanski', 'jezyk hiszpanski'],
          ['matematyka', 'matma'],
          ['edukacja obywatelska', 'eo', 'wos'],
          ['wychowanie fizyczne', 'wf']
        ];
        for (const group of aliases) {
          if (group.some(k => a.includes(k)) && group.some(k => b.includes(k))) {
            return true;
          }
        }
        return false;
      },

      getDayDiffFromToday(dateIso) {
        if (!dateIso) return 999;
        const m = String(dateIso).match(/^(\d{4})-(\d{2})-(\d{2})/);
        if (!m) return 999;
        const target = new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]));
        const now = new Date();
        const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
        return Math.round((target.getTime() - today.getTime()) / 86400000);
      },

      getItemWeekday(item) {
        if (item.dayKey) {
          const k = String(item.dayKey).toLowerCase();
          const map = { '1': 1, '2': 2, '3': 3, '4': 4, '5': 5, mon: 1, pon: 1, tue: 2, wt: 2, wed: 3, sr: 3, thu: 4, czw: 4, fri: 5, pt: 5 };
          if (map[k]) return map[k];
        }
        if (item.dateIso) {
          const m = String(item.dateIso).match(/^(\d{4})-(\d{2})-(\d{2})/);
          if (m) {
            const d = new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]));
            const wd = d.getDay();
            if (wd >= 1 && wd <= 5) return wd;
          }
        }
        return null;
      },

      getMatchingTerminarzForCell(dayNum, lessonSubject) {
        const st = this._ctx ? this._ctx.getState() : {};
        const items = Array.isArray(st.terminarz) ? st.terminarz : [];
        return items.filter(it => {
          if (it.isDone) return false;
          if (!this.subjectsMatch(lessonSubject, it.subject)) return false;
          const diff = this.getDayDiffFromToday(it.dateIso);
          if (diff < -1 || diff > 14) return false;
          const wd = this.getItemWeekday(it);
          return wd === null || wd === dayNum;
        });
      },

      getTerminarzBadgeClass(type) {
        const t = this.normalizeStr(type);
        if (t.includes('sprawdzian')) return 'term-pill-sprawdzian';
        if (t.includes('kartkow')) return 'term-pill-kartkowka';
        if (t.includes('odpowiedz')) return 'term-pill-odpowiedz';
        return 'term-pill-zadanie';
      },

      parseMinutes(hhmm) {
        const parts = String(hhmm).split(':');
        return (parseInt(parts[0], 10) || 0) * 60 + (parseInt(parts[1], 10) || 0);
      },

      formatSec(sec) {
        const s = Math.max(0, Math.floor(sec));
        const h = Math.floor(s / 3600);
        const m = Math.floor((s % 3600) / 60);
        const r = s % 60;
        const pad = (n) => (n < 10 ? '0' + n : String(n));
        return h > 0 ? `${h}:${pad(m)}:${pad(r)}` : `${pad(m)}:${pad(r)}`;
      },

      computeLiveStatus() {
        const st = this._ctx ? this._ctx.getState() : {};
        const className = (st.librus && st.librus.className) || 'AT MANS';
        const now = new Date();
        const jsDay = now.getDay();
        const nowSec = now.getHours() * 3600 + now.getMinutes() * 60 + now.getSeconds();
        const schedule = this.getScheduleMap();

        if (jsDay === 0 || jsDay === 6) {
          return {
            state: 'weekend',
            dayNum: jsDay,
            activeSlot: null,
            title: 'Weekend — Brak lekcji w AT MANS Łomża',
            sub: `Klasa ${className} — odpocznij od kompilatora. Następny tydzień zaczyna się w poniedziałek o 08:00.`,
            countdownLabel: 'Status',
            countdownVal: 'WOLNE',
            isRoom603Alert: false
          };
        }

        const dayLessons = schedule[jsDay] || {};
        const orderedSlots = this.bellSlots
          .filter(b => dayLessons[b.slot])
          .map(b => {
            const lesson = dayLessons[b.slot];
            const start = lesson.start || b.start;
            const end = lesson.end || b.end;
            return {slot: b.slot, start, end, startSec: this.parseMinutes(start) * 60,
              endSec: this.parseMinutes(end) * 60, lesson};
          });

        if (orderedSlots.length === 0) {
          return {
            state: 'after',
            dayNum: jsDay,
            activeSlot: null,
            title: 'Brak zaplanowanych lekcji na dziś',
            sub: `Klasa ${className} — dzień wolny od zajęć.`,
            countdownLabel: 'Status',
            countdownVal: 'WOLNE',
            isRoom603Alert: false
          };
        }

        for (let i = 0; i < orderedSlots.length; i++) {
          const cur = orderedSlots[i];
          const next = orderedSlots[i + 1] || null;
          if (nowSec >= cur.startSec && nowSec < cur.endSec) {
            const remSec = cur.endSec - nowSec;
            const remMin = Math.ceil(remSec / 60);
            const is603 = (cur.lesson.room || '').includes('603') || Boolean(next && (next.lesson.room || '').includes('603'));
            const nextTxt = next ? `Następna: ${next.lesson.subject} (${next.lesson.room}) o ${next.start}` : 'To ostatnia lekcja na dzisiaj!';
            return {
              state: 'lesson',
              dayNum: jsDay,
              activeSlot: cur.slot,
              title: `Trwa lekcja: ${cur.lesson.subject} • ${cur.lesson.room}`,
              sub: `Lekcja ${cur.slot} (${cur.start}–${cur.end}) • Do dzwonka: ${remMin} min • ${nextTxt}`,
              countdownLabel: 'Do dzwonka',
              countdownVal: this.formatSec(remSec),
              isRoom603Alert: is603
            };
          }
          if (nowSec < cur.startSec) {
            const remSec = cur.startSec - nowSec;
            const isBeforeFirst = (i === 0);
            const is603 = (cur.lesson.room || '').includes('603');
            return {
              state: isBeforeFirst ? 'before' : 'break',
              dayNum: jsDay,
              activeSlot: null,
              upcomingSlot: cur.slot,
              title: isBeforeFirst
                ? `Przed lekcjami — Pierwsza: ${cur.lesson.subject} (${cur.lesson.room})`
                : `Przerwa — Następna: ${cur.lesson.subject} • ${cur.lesson.room}`,
              sub: `Start lekcji ${cur.slot} o ${cur.start} (${cur.lesson.room})${cur.lesson.note ? ' • ' + cur.lesson.note : ''}`,
              countdownLabel: isBeforeFirst ? 'Do startu' : 'Do dzwonka',
              countdownVal: this.formatSec(remSec),
              isRoom603Alert: is603
            };
          }
        }

        return {
          state: 'after',
          dayNum: jsDay,
          activeSlot: null,
          title: `Po lekcjach — Zajęcia ${className} zakończone`,
          sub: 'Możesz bezpiecznie przejść do ZSA CodePad, Fiszkownika INF.03 lub Centrum Gier.',
          countdownLabel: 'Status',
          countdownVal: 'KONIEC',
          isRoom603Alert: false
        };
      },

      renderIndeksDay(info, className) {
        const today = new Date();
        const day = this.selectedDay ?? today.getDay();
        const isToday = day === today.getDay();
        const schedule = this.getScheduleMap()[day] || {};
        const state = this._ctx.getState();
        const entries = this.bellSlots.filter(slot => schedule[slot.slot]).map(slot => {
          const lesson = schedule[slot.slot];
          return {...slot, ...lesson, start: lesson.start || slot.start, end: lesson.end || slot.end};
        });
        const slot = isToday ? (info.activeSlot || info.upcomingSlot) : entries[0]?.slot;
        const main = entries.find(entry => entry.slot === slot);
        const date = new Date(today);
        const mondayIndex = d => (d + 6) % 7;
        date.setDate(today.getDate() + mondayIndex(day) - mondayIndex(today.getDay()));
        const dateLabel = date.toLocaleDateString('pl-PL', {weekday:'long',day:'numeric',month:'long'});
        const label = isToday && info.state === 'lesson' ? 'Teraz' : main && isToday ? 'Następna lekcja' : main ? 'Pierwsza lekcja' : 'Plan dnia';
        document.getElementById('indeks-plan-date').textContent = dateLabel;
        this.liveStateLabelEl.textContent = label;
        this.liveTitleEl.textContent = main?.subject || (entries.length ? 'Lekcje zakończone' : isToday && [0,6].includes(day) ? 'Dzień wolny' : 'Brak zajęć w planie');
        this.liveSubEl.textContent = main ? main.start + '–' + main.end : className;
        this.roomPlaque.hidden = !main?.room;
        this.roomPlaque.querySelector('b').textContent = (main?.room || '').replace(/^s\.\s*/i, '');
        this.countdownValEl.parentElement.hidden = !main || !isToday;
        this.countdownLabelEl.textContent = info.countdownLabel;
        this.countdownValEl.textContent = info.countdownVal;
        const line = this.dayButtons.querySelector('.indeks-day-line');
        const selected = this.dayButtons.querySelector('[data-day="' + day + '"]');
        this.dayButtons.querySelectorAll('button').forEach(item => item.setAttribute('aria-pressed', String(item === selected)));
        line.hidden = !selected;
        if (selected) {
          line.style.width = selected.offsetWidth + 'px';
          line.style.transform = 'translateX(' + selected.offsetLeft + 'px)';
        }
        const upcoming = main ? entries.filter(entry => entry.slot > main.slot) : entries;
        const signature = JSON.stringify([day, upcoming, state.terminarz]);
        if (signature === this.daySignature) return;
        this.daySignature = signature;
        this.dayList.replaceChildren();
        for (const entry of upcoming) {
          const row = document.createElement('button');
          row.type = 'button'; row.className = 'indeks-lesson';
          row.dataset.day = day; row.dataset.slot = entry.slot;
          const time = document.createElement('time'); time.textContent = entry.start;
          const subject = document.createElement('span'); subject.textContent = entry.subject;
          const room = document.createElement('span'); room.className = 'indeks-room-num';
          room.textContent = (entry.room || '—').replace(/^s\.\s*/i, '');
          row.append(time, subject, room);
          const events = this.getMatchingTerminarzForCell(day, entry.subject);
          if (events.length) {
            const ev = events[0];
            subject.append(' · ' + ev.type);
            const prepChip = document.createElement('span');
            prepChip.className = 'indeks-zas-prep-chip';
            prepChip.setAttribute('role', 'button');
            prepChip.setAttribute('tabindex', '0');
            prepChip.setAttribute('data-subject', ev.subject || entry.subject || 'INF.03');
            prepChip.setAttribute('data-type', ev.type || 'Sprawdzian');
            prepChip.setAttribute('data-topic', ev.topic || '');
            prepChip.setAttribute('data-date', ev.dateIso || '');
            prepChip.setAttribute('data-room', ev.room || entry.room || '');
            prepChip.textContent = 'Przygotuj z ZAS';
            subject.append(' ', prepChip);
          }
          this.dayList.append(row);
        }
      },

      updateLiveStatus() {
        const st = this._ctx ? this._ctx.getState() : {};
        const className = (st.librus && st.librus.className) || 'AT MANS';
        const info = this.computeLiveStatus();

        this.renderIndeksDay(info, className);
        if (this.room603BadgeEl) this.room603BadgeEl.style.display = info.isRoom603Alert && (this.selectedDay ?? info.dayNum) === info.dayNum ? 'inline-flex' : 'none';

        if (this.tbodyEl) {
          this.tbodyEl.querySelectorAll('.tt-lesson-cell').forEach(cell => {
            const d = Number(cell.getAttribute('data-day'));
            const s = Number(cell.getAttribute('data-slot'));
            cell.classList.toggle('is-active-lesson', info.state === 'lesson' && d === info.dayNum && s === info.activeSlot);
          });
        }
      },

      formatSyncTime(iso) {
        if (!iso) return 'Zsynchronizowano: teraz';
        const d = new Date(iso);
        if (isNaN(d.getTime())) return `Zsynchronizowano: ${iso}`;
        return `Zsynchronizowano: ${d.toLocaleString('pl-PL', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })}`;
      },

      renderAll() {
        const st = this._ctx ? this._ctx.getState() : {};
        const isConnected = Boolean(st.librus && st.librus.isConnected);
        const terminarz = Array.isArray(st.terminarz) ? st.terminarz : [];
        const pendingCount = terminarz.filter(x => !x.isDone).length;

        this.updateHellScheduleBanner();

        const navBadge = document.getElementById('nav-terminarz-badge');
        if (navBadge) {
          navBadge.style.display = (isConnected && pendingCount > 0) ? 'inline-flex' : 'none';
          navBadge.textContent = String(pendingCount);
        }

        if (this.unlinkedCardEl) this.unlinkedCardEl.style.display = isConnected ? 'none' : 'flex';
        if (this.connectedWorkspaceEl) this.connectedWorkspaceEl.style.display = isConnected ? 'block' : 'none';

        if (!isConnected) return;

        const cls = (st.librus && st.librus.className) || 'Klasa ZSA';
        if (this.classBadgeEl) this.classBadgeEl.textContent = cls;
        if (this.modePillEl) {
          const isDemo = Boolean(st.librus && st.librus.isDemoMode);
          this.modePillEl.textContent = isDemo ? '· demo' : '· połączono';
          this.modePillEl.classList.toggle('is-live', !isDemo);
        }
        if (this.syncedAtEl) this.syncedAtEl.textContent = this.formatSyncTime(st.librus && st.librus.syncedAt);
        if (this.subTerminarzLabel) this.subTerminarzLabel.textContent = `Terminarz (${pendingCount})`;
        if (this.timetableHeadingEl) this.timetableHeadingEl.textContent = `Plan Lekcji — Klasa ${cls} (Poniedziałek – Piątek)`;

        this.setSubTab(this.activeSubTab, true);
        this.renderTable();
        this.updateLiveStatus();
        this.showDefaultLore();
        this.renderTerminarz();
      },

      renderTable() {
        if (!this.tbodyEl) return;
        const schedule = this.getScheduleMap();
        const today = new Date().getDay();

        if (this.tableEl) {
          this.tableEl.querySelectorAll('thead th[data-day]').forEach(th => {
            th.classList.toggle('is-today', Number(th.getAttribute('data-day')) === today);
          });
        }

        const st = this._ctx ? this._ctx.getState() : {};
        const hellActive = Boolean(st.hellSchedule && st.hellSchedule.active);
        const hellSubject = (st.hellSchedule && st.hellSchedule.dislikedSubject) || 'Matematyka';

        this.tbodyEl.innerHTML = this.bellSlots.map(slotInfo => {
          const cells = [1, 2, 3, 4, 5].map(day => {
            const rawEntry = (schedule[day] && schedule[day][slotInfo.slot]) || null;
            const entry = hellActive
              ? { subject: hellSubject, room: 's. 603', isSubstitution: true, note: 'Piekło Planu Lekcji' }
              : rawEntry;
            const isToday = (day === today);
            if (!entry) {
              return `<td class="tt-empty-cell ${isToday ? 'is-today' : ''}">—</td>`;
            }
            const is603 = (entry.room || '').includes('603') || Boolean(entry.isSubstitution);
            const key = `${day}-${slotInfo.slot}`;
            const isSelected = (key === this.selectedCellKey);
            const matchedEvents = this.getMatchingTerminarzForCell(day, entry.subject);

            const badgesHtml = matchedEvents.length > 0
              ? `<div class="tt-terminarz-stack">
                  ${matchedEvents.slice(0, 2).map(ev => `
                    <div class="tt-term-row" title="${escapeHtml(`${ev.dateIso || ''} • ${ev.type}: ${ev.topic}`)}">
                      <span class="tt-term-pill ${this.getTerminarzBadgeClass(ev.type)}">${escapeHtml((ev.type || 'TEST').toUpperCase())}</span>
                      <button type="button" class="tt-practice-btn tt-zas-prep-btn"
                              data-subject="${escapeHtml(ev.subject || entry.subject || 'INF.03')}"
                              data-type="${escapeHtml(ev.type || 'Sprawdzian')}"
                              data-topic="${escapeHtml(ev.topic || '')}"
                              data-date="${escapeHtml(ev.dateIso || '')}"
                              data-room="${escapeHtml(ev.room || entry.room || '')}">Przygotuj z ZAS</button>
                    </div>
                  `).join('')}
                </div>`
              : '';

            return `
              <td class="tt-lesson-cell ${isToday ? 'is-today' : ''} ${is603 ? 'is-room-603' : ''} ${hellActive ? 'is-hell-cell' : ''} ${isSelected ? 'is-selected' : ''} ${matchedEvents.length > 0 ? 'has-terminarz' : ''}"
                  data-day="${day}" data-slot="${slotInfo.slot}" data-room="${escapeHtml(entry.room)}">
                <div class="tt-subject">${escapeHtml(entry.subject)}</div>
                <div class="tt-meta-row">
                  <span class="tt-room-pill ${is603 ? 'room-603-pill' : ''}">${escapeHtml(entry.room || '—')}</span>
                  ${hellActive ? '<span class="tt-sub-badge">PIEKŁO PLANU</span>' : (is603 ? '<span class="tt-sub-badge">ZASTĘPSTWO • MISTER E.</span>' : '')}
                </div>
                ${badgesHtml}
              </td>
            `;
          }).join('');

          return `
            <tr>
              <td class="tt-slot-cell tabular-nums">
                <span class="tt-slot-num">${slotInfo.slot}</span>
                <span class="tt-slot-time">${slotInfo.start}–${slotInfo.end}</span>
              </td>
              ${cells}
            </tr>
          `;
        }).join('');

        this.tbodyEl.querySelectorAll('.tt-practice-btn').forEach(btn => {
          btn.onclick = (e) => {
            e.stopPropagation();
            this.triggerZasStudyPrep({
              subject: btn.getAttribute('data-subject') || 'INF.03',
              type: btn.getAttribute('data-type') || 'Sprawdzian',
              topic: btn.getAttribute('data-topic') || '',
              dateIso: btn.getAttribute('data-date') || '',
              room: btn.getAttribute('data-room') || ''
            });
          };
        });

        this.tbodyEl.querySelectorAll('.tt-lesson-cell').forEach(cell => {
          cell.onclick = () => {
            const day = Number(cell.getAttribute('data-day'));
            const slot = Number(cell.getAttribute('data-slot'));
            this.selectedCellKey = `${day}-${slot}`;
            this.tbodyEl.querySelectorAll('.tt-lesson-cell').forEach(c => c.classList.remove('is-selected'));
            cell.classList.add('is-selected');
            this.renderRoomLore(day, slot);
          };
        });
      },

      triggerZasStudyPrep(item) {
        const payload = {
          subject: (item && item.subject) || 'INF.03',
          type: (item && item.type) || 'Sprawdzian',
          topic: (item && item.topic) || '',
          dateIso: (item && item.dateIso) || '',
          room: (item && item.room) || ''
        };
        if (global.ZsaBridge) {
          global.ZsaBridge.send('terminarz_prep_zas', payload);
          global.ZsaBridge.playSound('pass');
        }
        if (this._ctx) {
          this._ctx.showToast(`Uruchamiam Asystenta ZAS: ${payload.type} (${payload.subject})...`, 'sparkles');
        }
      },

      triggerPracticeExam(subject, reason) {
        if (global.ZsaBridge) {
          global.ZsaBridge.send('exam_start_subject', { subject: subject, reason: reason });
          global.ZsaBridge.playSound('pass');
        }
        if (this._ctx) {
          this._ctx.showToast(`Uruchamiam szybki test powtórkowy: ${subject}`, 'graduation');
        }
      },

      renderTerminarz() {
        if (!this.termListEl) return;
        const st = this._ctx ? this._ctx.getState() : {};
        const allItems = Array.isArray(st.terminarz) ? st.terminarz.slice() : [];

        const filtered = allItems.filter(it => {
          if (this.terminarzFilter === 'done') return Boolean(it.isDone);
          if (this.terminarzFilter === 'all') return true;
          if (it.isDone) return false;
          if (this.terminarzFilter === 'Zadanie') {
            return it.type === 'Zadanie' || it.type === 'Projekt' || it.type === 'Odpowiedź';
          }
          return it.type === this.terminarzFilter;
        });

        filtered.sort((a, b) => {
          if (Boolean(a.isDone) !== Boolean(b.isDone)) return a.isDone ? 1 : -1;
          return String(a.dateIso || '').localeCompare(String(b.dateIso || ''));
        });

        if (filtered.length === 0) {
          this.termListEl.innerHTML = `
            <div class="terminarz-empty-card">
              <div class="term-empty-icon">${icon('check-circle', 28)}</div>
              <h3>Brak wpisów dla wybranego filtra</h3>
              <p>Dodaj własny sprawdzian, kartkówkę lub zadanie przyciskiem „+ Dodaj wpis do Terminarza”.</p>
            </div>
          `;
          return;
        }

        this.termListEl.innerHTML = filtered.map(item => {
          const diff = this.getDayDiffFromToday(item.dateIso);
          let countdownText = item.dateIso || 'Brak daty';
          let countdownCls = 'cd-later';
          if (item.isDone) {
            countdownText = 'ZALICZONO';
            countdownCls = 'cd-done';
          } else if (diff < 0) {
            countdownText = `Po terminie (${Math.abs(diff)}d)`;
            countdownCls = 'cd-past';
          } else if (diff === 0) {
            countdownText = 'DZIŚ!';
            countdownCls = 'cd-today';
          } else if (diff === 1) {
            countdownText = 'Jutro';
            countdownCls = 'cd-tomorrow';
          } else {
            countdownText = `Za ${diff} dni`;
            countdownCls = 'cd-later';
          }

          const pillCls = this.getTerminarzBadgeClass(item.type);
          const sourceLabel = item.fromLibrus ? 'Librus' : 'Własny';

          return `
            <div class="terminarz-card ${item.isDone ? 'is-done' : ''}" data-id="${escapeHtml(item.id)}">
              <div class="term-card-left">
                <div class="term-countdown-pill ${countdownCls} tabular-nums">${escapeHtml(countdownText)}</div>
                <div class="term-date-sub tabular-nums">${escapeHtml(item.dateIso || '')}</div>
              </div>
              <div class="term-card-body">
                <div class="term-card-top">
                  <span class="tt-term-pill ${pillCls}">${escapeHtml((item.type || 'Sprawdzian').toUpperCase())}</span>
                  <span class="term-subject">${escapeHtml(item.subject || '')}</span>
                  ${item.room ? `<span class="tt-room-pill">${escapeHtml(item.room)}</span>` : ''}
                  <span class="term-source-tag ${item.fromLibrus ? 'src-librus' : 'src-custom'}">${sourceLabel}</span>
                </div>
                <div class="term-topic">${escapeHtml(item.topic || 'Zakres z ostatnich lekcji')}</div>
              </div>
              <div class="term-card-actions">
                <label class="term-done-check" title="Oznacz jako zaliczone">
                  <input type="checkbox" class="term-toggle-done" data-id="${escapeHtml(item.id)}" ${item.isDone ? 'checked' : ''}>
                  <span>Zaliczono</span>
                </label>
                ${!item.isDone ? `
                  <button type="button" class="zsa-btn zsa-btn-primary zsa-btn-sm term-practice-btn term-zas-prep-btn"
                          data-subject="${escapeHtml(item.subject || 'INF.03')}"
                          data-type="${escapeHtml(item.type || 'Sprawdzian')}"
                          data-topic="${escapeHtml(item.topic || '')}"
                          data-date="${escapeHtml(item.dateIso || '')}"
                          data-room="${escapeHtml(item.room || '')}">
                    ${icon('sparkles', 13)} Przygotuj z ZAS
                  </button>
                ` : ''}
                <button type="button" class="btn-icon term-delete-btn" data-id="${escapeHtml(item.id)}" title="Usuń wpis">
                  ${icon('trash', 14)}
                </button>
              </div>
            </div>
          `;
        }).join('');

        this.termListEl.querySelectorAll('.term-toggle-done').forEach(chk => {
          chk.onchange = () => {
            const id = chk.getAttribute('data-id');
            const isDone = chk.checked;
            if (global.ZsaBridge) global.ZsaBridge.send('terminarz_toggle_done', { id: id, isDone: isDone });
            if (global.ZsaBridge && (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView())) {
              const target = (st.terminarz || []).find(x => x.id === id);
              if (target) target.isDone = isDone;
              this.renderAll();
            }
          };
        });

        this.termListEl.querySelectorAll('.term-practice-btn').forEach(btn => {
          btn.onclick = () => {
            this.triggerZasStudyPrep({
              subject: btn.getAttribute('data-subject') || 'INF.03',
              type: btn.getAttribute('data-type') || 'Sprawdzian',
              topic: btn.getAttribute('data-topic') || '',
              dateIso: btn.getAttribute('data-date') || '',
              room: btn.getAttribute('data-room') || ''
            });
          };
        });

        this.termListEl.querySelectorAll('.term-delete-btn').forEach(btn => {
          btn.onclick = () => {
            const id = btn.getAttribute('data-id');
            if (global.ZsaBridge) global.ZsaBridge.send('terminarz_delete', { id: id });
            if (global.ZsaBridge && (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView())) {
              st.terminarz = (st.terminarz || []).filter(x => x.id !== id);
              this.renderAll();
            }
            if (this._ctx) this._ctx.showToast('Usunięto wpis z Terminarza.', 'trash');
          };
        });
      },

      submitNewTerminarzItem() {
        const dateIso = (this.termInputDate && this.termInputDate.value) || new Date().toISOString().slice(0, 10);
        const type = (this.termInputType && this.termInputType.value) || 'Sprawdzian';
        const subject = (this.termInputSubject && this.termInputSubject.value.trim()) || '';
        const topic = (this.termInputTopic && this.termInputTopic.value.trim()) || '';
        const room = (this.termInputRoom && this.termInputRoom.value.trim()) || '';
        if (!subject || !topic) return;

        const m = dateIso.match(/^(\d{4})-(\d{2})-(\d{2})/);
        let dayKey = '1';
        if (m) {
          const wd = new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3])).getDay();
          dayKey = (wd >= 1 && wd <= 5) ? String(wd) : '1';
        }

        const payload = { dateIso, dayKey, type, subject, topic, room };
        if (global.ZsaBridge) global.ZsaBridge.send('terminarz_add', payload);

        if (global.ZsaBridge && (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView())) {
          const st = this._ctx ? this._ctx.getState() : null;
          if (st) {
            st.terminarz = Array.isArray(st.terminarz) ? st.terminarz : [];
            st.terminarz.push(Object.assign({ id: `local_${Date.now()}`, fromLibrus: false, isDone: false }, payload));
            this.renderAll();
          }
        }

        if (this.termInputSubject) this.termInputSubject.value = '';
        if (this.termInputTopic) this.termInputTopic.value = '';
        if (this.termInputRoom) this.termInputRoom.value = '';
        if (this.termFormEl) this.termFormEl.style.display = 'none';
        if (global.ZsaBridge) global.ZsaBridge.playSound('pass');
        if (this._ctx) this._ctx.showToast(`Dodano ${type.toLowerCase()} z przedmiotu ${subject} do Terminarza.`, 'check');
      },

      showDefaultLore() {
        const parts = (this.selectedCellKey || '1-5').split('-');
        this.renderRoomLore(Number(parts[0]) || 1, Number(parts[1]) || 5);
      },

      renderRoomLore(day, slot) {
        const schedule = this.getScheduleMap();
        const entry = (schedule[day] && schedule[day][slot]) || null;
        if (!entry) return;

        const slotInfo = this.bellSlots.find(b => b.slot === slot) || { start: '', end: '' };
        const roomKey = entry.room || 's. 606';
        const lore = this.roomLore[roomKey] || {
          floor: 'AT MANS w Łomży',
          threat: 'RYGOR: STANDARDOWY',
          threatLevel: 'normal',
          title: `Karta Sali AT MANS — ${roomKey}`,
          desc: `Sala zajęć dla przedmiotu „${entry.subject}”. Pamiętaj o wyłączonych kartach AI przed dzwonkiem.`
        };

        if (this.loreBadgeEl) this.loreBadgeEl.textContent = roomKey.toUpperCase();
        if (this.loreTitleEl) this.loreTitleEl.textContent = lore.title;
        if (this.loreMetaEl) {
          const dayLbl = this.dayNames[day] || '';
          this.loreMetaEl.textContent = `${lore.floor} • ${dayLbl}, lekcja ${slot} (${slotInfo.start}–${slotInfo.end}) • ${entry.subject}`;
        }
        if (this.loreThreatEl) {
          this.loreThreatEl.textContent = lore.threat;
          this.loreThreatEl.className = `room-lore-threat level-${lore.threatLevel || 'normal'}`;
        }
        if (this.loreDescEl) {
          this.loreDescEl.textContent = entry.note ? `${lore.desc} [${entry.note}]` : lore.desc;
        }
        if (this.loreCardEl) {
          this.loreCardEl.classList.toggle('is-room-603-dossier', roomKey.includes('603'));
        }
      }
    },

    // ========================================================================
    // APP 7: GENERATOR WYMÓWEK DLA NAUCZYCIELA (48 AUTHENTIC POLISH EXCUSES)
    // ========================================================================
    wymowki: {
      _ctx: null,
      lastExcuse: '',
      history: [],
      localCount: 0,

      templates: {
        1: [
          'Przepraszam za spóźnienie na {subject} w {room} — autobus MZK w Łomży utknął na światłach i kierowca sprawdzał rozkład dwa razy.',
          'Zeszyt z {subject} został na biurku, bo rano pakowałem pendrive z kopią zapasową projektu do {room}.',
          'Zadanie z {subject} rozwiązałem w domu, ale przy wychodzeniu z domu pomyliłem plecak ze strojem na WF.',
          'Nie zdążyłem wydrukować pracy na {subject}, bo drukarka w domu odmówiła współpracy dokładnie przy ostatniej stronie.',
          'Proszę o wyrozumiałość na {subject} — miałem wizytę u dentysty i biegłem prosto do {room}, żeby nie stracić obecności.',
          'Na {subject} przygotowałem notatki w wersji cyfrowej, niestety rozładował mi się laptop przed wejściem do {room}.',
          'Przepraszam, że nie oddałem zadania z {subject} — pomagałem młodszemu rodzeństwu odnaleźć zagubioną legitymację.',
          'Wczoraj wieczorem w naszym bloku wyłączono prąd na dwie godziny, przez co nie dokończyłem zadania z {subject}.',
          'Miałem zaplanowane powtórzenie materiału z {subject}, ale źle wpisałem godzinę lekcji w {room} do kalendarza.',
          'Panie Profesorze, zadanie z {subject} jest prawie gotowe — brakuje mi tylko jednego wniosku, mogę je donieść na następnej przerwie do {room}?',
          'Przepraszam za brak podręcznika na {subject} — pożyczyłem go koledze z równoległej klasy przed sprawdzianem.',
          'Rano zaciął się zamek w mojej szafce na korytarzu, więc ledwo zdążyłem dotrzeć do {room} na {subject}.',
          'Przygotowałem referat na {subject}, ale zapisałem go na szkolnym dysku, do którego chwilowo wygasła mi sesja.',
          'Nie mogłem dokończyć ćwiczeń z {subject}, bo w domu aktualizował się router i straciłem dostęp do materiałów w Librusie.',
          'Pomyliłem piętra w budynku AT MANS i najpierw czekałem na {subject} piętro niżej zamiast pod {room}.',
          'Przepraszam, źle zrozumiałem numer strony w poleceniu z {subject} — zrobiłem sąsiednie zadania zamiast właściwego.'
        ],
        2: [
          'Mój projekt na {subject} działał idealnie na localhost, ale przed wejściem do {room} wyskoczył błąd CORS i padł Apache w XAMPP-ie.',
          'Zrobiłem zadanie z {subject}, ale podczas git push --force przypadkowo nadpisałem gałąź main pustym commitem „fix final v3”.',
          'Baza danych do {subject} wyparowała, bo kolega w {room} przetestował zapytanie DELETE FROM bez klauzuli WHERE.',
          'Windows Update uruchomił się sam o 07:45 i przez 40 minut konfigurował aktualizację, blokując dostęp do pliku z {subject}.',
          'Mój kod na {subject} kompilował się bez ostrzeżeń w domu, ale w {room} kompilator wykrył niewidzialny znak BOM w UTF-8.',
          'ZSA Guardian zablokował mi przeglądarkę podczas szukania dokumentacji do {subject}, bo w tytule strony pojawiło się słowo „AI”.',
          'Pendrive z zadaniem na {subject} wpadł w tryb tylko do odczytu RAW dokładnie w momencie podłączania go w {room}.',
          'Skrypt PHP na {subject} działał świetnie, dopóki nie zabrakło jednego średnika w linii 42 i nie wywołał białego ekranu śmierci.',
          'Docker z bazą MySQL na {subject} zużył 16 GB RAM-u i zawiesił laptopa tuż przed wyjściem na lekcję do {room}.',
          'Antywirus uznał mój program zaliczeniowy z {subject} za podejrzany heurystycznie i wrzucił plik .exe do kwarantanny.',
          'Miałem 100% zadania z {subject} w Visual Studio Code, ale nie włączyłem Auto Save przed restartem systemu.',
          'Na {subject} przygotowałem świetną prezentację w CSS Grid, lecz rzutnik w {room} wyświetla ją w rozdzielczości 800x600.',
          'Kabel RJ-45 w moim stanowisku w {room} ma luźny zatrzask i zgubił pakiety TCP dokładnie z moim zadaniem z {subject}.',
          'Zrobiłem kopię projektu z {subject} na Google Drive, ale nie wcisnąłem „Zsynchronizuj” przed zamknięciem klapy laptopa.',
          'Podczas migracji projektu z {subject} na nowszą wersję Node.js, folder node_modules urósł do 4 GB i zapchał cały dysk C:.',
          'Moje zapytanie SQL na {subject} wpadło w iloczyn kartezjański na czterech tabelach i serwer dalej zwraca rekordy.'
        ],
        3: [
          'Zostałem zatrzymany na VI piętrze pod s. 603 — Mister E. kazał mi wyrecytować specyfikację HTML5 przed wejściem na {subject} w {room}!',
          'Agent P. przejął mój pendrive z zadaniem z {subject} w ramach tajnego rytuału kabli Cat 6A na korytarzu przed {room}.',
          'ZSA OS 9.2.0 wyświetlił mi „Bardzo Ważną Aktualizację” z niebieskim ekranem BSOD dokładnie gdy eksportowałem pracę z {subject}!',
          'Haker M. włamał się w moje reklamy systemowe i przekierował moje notatki z {subject} prosto do zablokowanego sektora sali 603.',
          'Mój komputer uruchomił 5-minutowy losowy test z INF.03 i nie pozwolił mi wyjść z domu na {subject} w {room}, dopóki nie zdałem na 100%!',
          'Podczas robienia zadania z {subject} kliknąłem w ZSA Empire Clicker i serwerownia w piwnicy MANS przegrzała mój zasilacz.',
          'ZSA Guardian pomylił mój zeszyt do {subject} z nieautoryzowanym promptem i wystawił mi akt oskarżenia na 7 stron kontraktu.',
          'Na przerwie przed {subject} zakręciłem Kołem Fortuny ZSA, wypadła niezapowiedziana kartkówka i musiałem ewakuować się z {room} przez okno dialogowe.',
          'Asystent ZAS z pulpitu zablokował mi kursor myszy i zażądał 150 ZSA Coins okupu za odblokowanie prezentacji na {subject}.',
          'Kawa 500% kofeiny z automatu na parterze rozlała się na moją klawiaturę RGB bez klawisza AI, kasując całą pracę z {subject}.',
          'W {room} nastąpiła anomalia czasoprzestrzenna po zastępstwie w sali 603 — przyszedłem na {subject} punktualnie, ale zegar ZSA OS był w innej strefie!',
          'Mister W. wysłał dyplomatyczną depeszę do ZSA 24 TV, która zasłoniła mi cały pulpit podczas pisania pracy z {subject}.',
          'Moja kanapka ze sklepiku wpadła w tryb Flappy Kanapka między stosami podręczników INF.03 i zablokowała wejście do {room} na {subject}.',
          'Terminal zsa-sh włączył tryb Matrix po komendzie „hack oceny” i od tamtej pory moje zadanie z {subject} wyświetla się wyłącznie w kodzie binarnym.',
          'ZSA Brain Core v9.2.0 @ 4.20 GHz przeprowadził obowiązkową defragmentację moich notatek z {subject} i zarchiwizował je w chmurze MANS.',
          'System wykrył podejrzany brak entuzjazmu przed sprawdzianem z {subject} i przekierował mnie na Kwest Rehabilitacji przed dotarciem do {room}.'
        ]
      },

      tierMeta: {
        1: { label: 'Grzeczna', badge: 'POZIOM: GRZECZNA', cls: 'tier-1' },
        2: { label: 'Techniczna IT', badge: 'POZIOM: TECHNICZNA IT', cls: 'tier-2' },
        3: { label: 'Totalny Chaos ZSA', badge: 'POZIOM: TOTALNY CHAOS ZSA', cls: 'tier-3' }
      },

      init(ctx) {
        this._ctx = ctx;
        this.subjectEl = document.getElementById('excuse-subject');
        this.roomEl = document.getElementById('excuse-room');
        this.sliderEl = document.getElementById('excuse-intensity-slider');
        this.intensityLabelEl = document.getElementById('excuse-intensity-label');
        this.tierBadgeEl = document.getElementById('excuse-tier-badge');
        this.counterBadgeEl = document.getElementById('excuse-counter-badge');
        this.outputEl = document.getElementById('excuse-output-text');
        this.historyEl = document.getElementById('excuse-history-list');

        this.btnGenerate = document.getElementById('btn-excuse-generate');
        this.btnCopy = document.getElementById('btn-excuse-copy');
        this.btnTv = document.getElementById('btn-excuse-tv');

        if (this.sliderEl) {
          this.sliderEl.oninput = () => this.updateIntensityUi();
        }
        if (this.btnGenerate) {
          this.btnGenerate.onclick = () => this.generate(false);
        }
        if (this.btnCopy) {
          this.btnCopy.onclick = () => {
            if (!this.lastExcuse) this.generate(false);
            copyTextToClipboard(this.lastExcuse, () => {
              if (this._ctx) this._ctx.showToast('Skopiowano wymówkę do schowka.', 'copy');
            });
          };
        }
        if (this.btnTv) {
          this.btnTv.onclick = () => {
            if (!this.lastExcuse) this.generate(false);
            if (global.ZsaBridge) {
              global.ZsaBridge.send('excuse_generated', { excuseText: this.lastExcuse, broadcastToTv: true });
              global.ZsaBridge.playSound('news_bumper');
            }
            if (this._ctx) this._ctx.showToast('Nadano Twoją wymówkę na pasku pilnym ZSA 24 TV!', 'tv');
          };
        }

        this.updateIntensityUi();
        this.renderCounter();
      },

      syncState() {
        this.renderCounter();
      },

      updateIntensityUi() {
        const tier = Number(this.sliderEl ? this.sliderEl.value : 2) || 2;
        const meta = this.tierMeta[tier] || this.tierMeta[2];
        if (this.intensityLabelEl) {
          this.intensityLabelEl.textContent = meta.label;
          this.intensityLabelEl.className = `excuse-tier-pill ${meta.cls}`;
        }
        if (this.tierBadgeEl) {
          this.tierBadgeEl.textContent = meta.badge;
          this.tierBadgeEl.className = `excuse-tier-pill ${meta.cls}`;
        }
      },

      generateRandomText(overrideSubject, overrideRoom, overrideTier) {
        const tier = overrideTier || Number(this.sliderEl ? this.sliderEl.value : 2) || 2;
        const pool = this.templates[tier] || this.templates[2];
        const subject = overrideSubject || (this.subjectEl ? this.subjectEl.value : 'Pracownia INF.03');
        const room = overrideRoom || (this.roomEl ? this.roomEl.value : 's. 606');
        let raw = pool[Math.floor(Math.random() * pool.length)];
        if (pool.length > 1 && raw.replace(/\{subject\}/g, subject).replace(/\{room\}/g, room) === this.lastExcuse) {
          raw = pool[(pool.indexOf(raw) + 1) % pool.length];
        }
        return raw.replace(/\{subject\}/g, subject).replace(/\{room\}/g, room);
      },

      generate(broadcastToTv) {
        const tier = Number(this.sliderEl ? this.sliderEl.value : 2) || 2;
        const text = this.generateRandomText(null, null, tier);
        this.lastExcuse = text;
        this.localCount++;

        if (this.outputEl) this.outputEl.textContent = text;
        this.history.unshift({ text, tier, time: new Date().toLocaleTimeString('pl-PL', { hour: '2-digit', minute: '2-digit' }) });
        if (this.history.length > 12) this.history.pop();

        this.renderHistory();
        this.renderCounter();

        if (global.ZsaBridge) {
          global.ZsaBridge.send('excuse_generated', { excuseText: text, broadcastToTv: Boolean(broadcastToTv) });
          global.ZsaBridge.playSound('coin');
        }
      },

      renderCounter() {
        const st = this._ctx ? this._ctx.getState() : {};
        const count = Math.max(this.localCount, Number(st.excusesGeneratedCount) || 0);
        if (this.counterBadgeEl) this.counterBadgeEl.textContent = `Wygenerowano: ${count}`;
      },

      renderHistory() {
        if (!this.historyEl) return;
        if (this.history.length === 0) {
          this.historyEl.innerHTML = '<div class="calc-history-empty">Brak wylosowanych wymówek. Użyj generatora po lewej.</div>';
          return;
        }
        this.historyEl.innerHTML = this.history.map((item, idx) => {
          const meta = this.tierMeta[item.tier] || this.tierMeta[2];
          return `
            <div class="wymowka-hist-item" data-idx="${idx}" title="Kliknij, aby skopiować">
              <div class="wh-top">
                <span class="excuse-tier-pill ${meta.cls}">${meta.label}</span>
                <span class="wh-time tabular-nums">${escapeHtml(item.time)}</span>
              </div>
              <div class="wh-text">${escapeHtml(item.text)}</div>
            </div>
          `;
        }).join('');

        this.historyEl.querySelectorAll('.wymowka-hist-item').forEach(row => {
          row.onclick = () => {
            const idx = parseInt(row.getAttribute('data-idx'), 10);
            const entry = this.history[idx];
            if (entry) {
              copyTextToClipboard(entry.text, () => {
                if (this._ctx) this._ctx.showToast('Skopiowano wymówkę z historii.', 'copy');
              });
            }
          };
        });
      }
    },

    // ========================================================================
    // APP 8: INF.03 FISZKOWNIK (40 3D FLIP FLASHCARDS)
    // ========================================================================
    fiszki: {
      _ctx: null,
      STORAGE_KEY: 'zsa_fiszki_mastered_v7',
      activeCategory: 'all',
      deck: [],
      currentIndex: 0,
      isFlipped: false,
      masteredIds: new Set(),

      cards: [
        // HTML (7)
        { id: 'html_1', cat: 'HTML', q: 'Co oznacza deklaracja <!DOCTYPE html> na pierwszej linii pliku?', a: 'Informuje przeglądarkę, że dokument jest napisany w standardzie HTML5 i ma być renderowany w trybie zgodności ze standardami (standards mode).', tip: 'CKE sprawdza obecność <!DOCTYPE html> na samym początku każdego arkusza.' },
        { id: 'html_2', cat: 'HTML', q: 'Do czego służy atrybut alt w znaczniku <img>?', a: 'Określa tekst alternatywny wyświetlany, gdy obraz nie może zostać załadowany, oraz odczytywany przez czytniki ekranu dla osób niewidomych.', tip: 'Brak atrybutu alt na egzaminie INF.03 skutkuje utratą punktów za dostępność.' },
        { id: 'html_3', cat: 'HTML', q: 'Jak połączyć etykietę <label> z polem <input>?', a: 'Atrybut for="..." w <label> musi mieć dokładnie taką samą wartość jak atrybut id="..." w powiązanym elemencie <input>.', tip: 'Kliknięcie etykiety automatycznie aktywuje powiązane pole formularza.' },
        { id: 'html_4', cat: 'HTML', q: 'Czym różnią się metody wysyłania formularza GET i POST?', a: 'GET dokleja parametry jawnie do adresu URL (ograniczona długość), natomiast POST przesyła dane w ciele żądania HTTP (bezpieczniejsze dla haseł i dużych danych).', tip: 'Dla formularzy dodających rekordy do bazy w PHP zawsze używaj method="POST".' },
        { id: 'html_5', cat: 'HTML', q: 'Jakie znaczniki semantyczne HTML5 tworzą strukturę strony?', a: '<header>, <nav>, <main>, <section>, <article>, <aside>, <footer>.', tip: 'Zamiast samych <div> używaj semantycznych kontenerów zgodnie z układem z arkusza.' },
        { id: 'html_6', cat: 'HTML', q: 'Jak w tabeli HTML połączyć 2 komórki w poziomie i 3 w pionie?', a: 'Atrybut colspan="2" łączy kolumny w poziomie, a rowspan="3" łączy wiersze w pionie.', tip: 'Pamiętaj o zmniejszeniu liczby <td> w kolejnych wierszach przy użyciu rowspan.' },
        { id: 'html_7', cat: 'HTML', q: 'Do czego służy <meta name="viewport" content="width=device-width, initial-scale=1.0">?', a: 'Ustawia szerokość obszaru roboczego (viewport) na szerokość ekranu urządzenia i skalę początkową 1:1, umożliwiając poprawne działanie RWD.', tip: 'Obowiązkowy element sekcji <head> w nowoczesnych stronach responsywnych.' },
        // CSS (7)
        { id: 'css_1', cat: 'CSS', q: 'Co zmienia właściwość box-sizing: border-box;?', a: 'Sprawia, że podane width i height obejmują już padding oraz border, dzięki czemu element nie powiększa się poza zadeklarowany wymiar.', tip: 'Złota reguła w arkuszach INF.03 przy układach kolumnowych.' },
        { id: 'css_2', cat: 'CSS', q: 'Czym różni się selektor .klasa od #identyfikator?', a: 'Kropka (.klasa) stylować może wiele elementów z atrybutem class, a kratka (#id) dotyczy unikalnego elementu i ma wyższą specyficzność.', tip: 'Specyficzność: inline (1000) > #id (100) > .class (10) > element (1).' },
        { id: 'css_3', cat: 'CSS', q: 'Jak wyśrodkować element w pionie i poziomie za pomocą Flexboxa?', a: 'Na rodzicu ustaw: display: flex; justify-content: center; align-items: center;', tip: 'justify-content działa wzdłuż osi głównej, align-items wzdłuż osi poprzecznej.' },
        { id: 'css_4', cat: 'CSS', q: 'Jaka jest różnica między margin a padding?', a: 'Padding to odstęp wewnętrzny między treścią a ramką (border), a margin to odstęp zewnętrzny od sąsiednich elementów.', tip: 'Tło elementu wypełnia padding, ale nie wypełnia margin.' },
        { id: 'css_5', cat: 'CSS', q: 'Do czego służy reguła @media (max-width: 768px) { ... }?', a: 'Stosuje zawarte w niej style wyłącznie wtedy, gdy szerokość okna przeglądarki wynosi maksymalnie 768 pikseli (Responsive Web Design).', tip: 'Podstawa układów mobilnych w zadaniach egzaminacyjnych.' },
        { id: 'css_6', cat: 'CSS', q: 'Czym różni się position: relative od position: absolute?', a: 'Relative przesuwa element względem jego normalnej pozycji (zachowując miejsce), a absolute pozycjonuje go względem najbliższego przodka o position innym niż static.', tip: 'Aby absolutnie pozycjonować element wewnątrz karty, nadaj karcie position: relative.' },
        { id: 'css_7', cat: 'CSS', q: 'Co robi pseudoklasa :hover oraz :nth-child(even)?', a: ':hover aktywuje style po najechaniu kursorem, a :nth-child(even) wybiera co drugi (parzysty) element potomny (np. paski zebry w tabeli).', tip: 'Często wymagane w arkuszach INF.03 do podświetlania wierszy tabeli.' },
        // JS (7)
        { id: 'js_1', cat: 'JS', q: 'Czym różnią się zmienne var, let i const w JavaScript?', a: 'var ma zasięg funkcyjny i podlega hoistingowi z undefined; let i const mają zasięg blokowy {}, przy czym const nie pozwala na ponowne przypisanie referencji.', tip: 'Domyślnie używaj const, a let tylko gdy wartość zmiennej będzie nadpisywana.' },
        { id: 'js_2', cat: 'JS', q: 'Jaka jest różnica między == a === w JavaScript?', a: '== porównuje wartości po automatycznej konwersji typów (np. "5" == 5 to true), a === sprawdza ścisłą równość wartości ORAZ typu ("5" === 5 to false).', tip: 'Zawsze preferuj ścisłe porównanie === oraz !==.' },
        { id: 'js_3', cat: 'JS', q: 'Jak pobrać element z DOM po ID oraz po selektorze CSS?', a: 'document.getElementById("nazwa") lub document.querySelector("#nazwa") / document.querySelectorAll(".klasa").', tip: 'querySelector zwraca pierwszy pasujący element, a querySelectorAll zwraca NodeList.' },
        { id: 'js_4', cat: 'JS', q: 'Czym różni się innerHTML od textContent?', a: 'innerHTML parsuje i wstawia znaczniki HTML (ryzyko XSS przy danych użytkownika), natomiast textContent wstawia czysty tekst bezpiecznie i szybciej.', tip: 'Używaj textContent do wyświetlania tekstów wpisanych przez użytkownika.' },
        { id: 'js_5', cat: 'JS', q: 'Jak zatrzymać domyślne przeładowanie strony przy wysyłaniu formularza w JS?', a: 'Wywołaj event.preventDefault() wewnątrz funkcji obsługującej zdarzenie "submit".', tip: 'Pozwala to wykonać walidację formularza przed wysłaniem lub obsłużyć go lokalnie.' },
        { id: 'js_6', cat: 'JS', q: 'Do czego służą metody tablicowe map(), filter() i reduce()?', a: 'map() transformuje każdy element w nową tablicę, filter() zwraca podzbiór spełniający warunek, a reduce() agreguje tablicę do jednej wartości.', tip: 'Żadna z tych metod nie mutuje oryginalnej tablicy.' },
        { id: 'js_7', cat: 'JS', q: 'Jak zapisać i odczytać obiekt JS w localStorage?', a: 'Zapis: localStorage.setItem("k", JSON.stringify(obj)); Odczyt: JSON.parse(localStorage.getItem("k")).', tip: 'localStorage przechowuje wyłącznie łańcuchy znaków (stringi).' },
        // PHP (7)
        { id: 'php_1', cat: 'PHP', q: 'Jak nawiązać połączenie z bazą MySQL w PHP (styl proceduralny INF.03)?', a: '$conn = mysqli_connect("localhost", "root", "", "nazwa_bazy"); — po zakończeniu pracy zamknij przez mysqli_close($conn).', tip: 'W kluczach CKE zamknięcie połączenia mysqli_close() jest osobno punktowane!' },
        { id: 'php_2', cat: 'PHP', q: 'Jak pobrać wszystkie wiersze z wyniku zapytania mysqli_query()?', a: 'W pętli while ($row = mysqli_fetch_assoc($result)) { echo $row["kolumna"]; } lub mysqli_fetch_array($result).', tip: 'mysqli_fetch_assoc() zwraca tablicę asocjacyjną indeksowaną nazwami kolumn.' },
        { id: 'php_3', cat: 'PHP', q: 'Jak sprawdzić w PHP, czy pole formularza POST zostało przesłane i nie jest puste?', a: 'if (isset($_POST["pole"]) && !empty($_POST["pole"])) { ... }', tip: 'Chroni przed ostrzeżeniem "Undefined array key" przy pierwszym wejściu na stronę.' },
        { id: 'php_4', cat: 'PHP', q: 'Czym różni się $_SESSION od $_COOKIE w PHP?', a: 'Dane sesji ($_SESSION) przechowywane są po stronie serwera (wymagają session_start()), natomiast ciasteczka ($_COOKIE) zapisywane są w przeglądarce klienta.', tip: 'session_start() musi być wywołane przed wysłaniem jakiegokolwiek kodu HTML.' },
        { id: 'php_5', cat: 'PHP', q: 'Jak bezpiecznie zabezpieczyć zapytanie SQL w PHP przed SQL Injection?', a: 'Stosując zapytania przygotowane (Prepared Statements): $stmt = $conn->prepare("SELECT ... WHERE id = ?"); $stmt->bind_param("i", $id); $stmt->execute();', tip: 'Nigdy nie sklejaj surowego $_GET/$_POST bezpośrednio z tekstem SQL.' },
        { id: 'php_6', cat: 'PHP', q: 'Jak zahashować i zweryfikować hasło użytkownika w PHP?', a: 'Hashowanie: password_hash($haslo, PASSWORD_DEFAULT); Weryfikacja: password_verify($haslo, $hashZBazy).', tip: 'Funkcje md5() i sha1() są przestarzałe i niebezpieczne dla haseł.' },
        { id: 'php_7', cat: 'PHP', q: 'Do czego służy funkcja htmlspecialchars() w PHP?', a: 'Zamienia znaki specjalne HTML (<, >, ", &) na encje HTML, zabezpieczając stronę przed atakami XSS przy wypisywaniu danych użytkownika.', tip: 'Stosuj przy każdym echo danych pochodzących od użytkownika.' },
        // SQL (7)
        { id: 'sql_1', cat: 'SQL', q: 'Jaka jest różnica między klauzulą WHERE a HAVING w SQL?', a: 'WHERE filtruje pojedyncze wiersze PRZED grupowaniem (GROUP BY), natomiast HAVING filtruje całe grupy PO agregacji (np. HAVING COUNT(*) > 5).', tip: 'Funkcji agregujących (COUNT, SUM, AVG) nie wolno używać w WHERE.' },
        { id: 'sql_2', cat: 'SQL', q: 'Czym różni się INNER JOIN od LEFT JOIN?', a: 'INNER JOIN zwraca tylko pasujące wiersze z obu tabel, a LEFT JOIN zwraca wszystkie wiersze z lewej tabeli i pasujące z prawej (lub NULL, gdy brak dopasowania).', tip: 'Warunek złączenia podajemy po słowie kluczowym ON.' },
        { id: 'sql_3', cat: 'SQL', q: 'Jak wstawić nowy rekord i jak zaktualizować istniejący w SQL?', a: 'INSERT INTO tabela (kol1, kol2) VALUES ("a", 1); oraz UPDATE tabela SET kol1 = "b" WHERE id = 5;', tip: 'Brak klauzuli WHERE w UPDATE lub DELETE modyfikuje/usuwa CAŁĄ tabelę!' },
        { id: 'sql_4', cat: 'SQL', q: 'Co to jest klucz główny (PRIMARY KEY) i klucz obcy (FOREIGN KEY)?', a: 'PRIMARY KEY jednoznacznie identyfikuje każdy rekord (unikalny, NOT NULL). FOREIGN KEY wskazuje na klucz główny innej tabeli, wymuszając integralność referencyjną.', tip: 'W MySQL klucz główny często łączymy z atrybutem AUTO_INCREMENT.' },
        { id: 'sql_5', cat: 'SQL', q: 'Jak utworzyć użytkownika bazy danych i nadać mu uprawnienia w MySQL (INF.03)?', a: 'CREATE USER "jan"@"localhost" IDENTIFIED BY "haslo"; GRANT SELECT, INSERT ON baza.* TO "jan"@"localhost";', tip: 'Bardzo częste zadanie #4 w części bazodanowej egzaminu INF.03.' },
        { id: 'sql_6', cat: 'SQL', q: 'Jak usunąć duplikaty z wyników zapytania SELECT oraz ograniczyć liczbę wierszy?', a: 'Słowo kluczowe SELECT DISTINCT usuwa duplikaty, a klauzula LIMIT n (np. LIMIT 5) ogranicza liczbę zwracanych rekordów.', tip: 'W połączeniu z ORDER BY kolumna DESC łatwo wyciągnąć TOP 5 wyników.' },
        { id: 'sql_7', cat: 'SQL', q: 'Jak działa operator LIKE w zapytaniach SQL?', a: 'Wyszukuje wzorzec w tekście: % zastępuje dowolny ciąg znaków (0 lub więcej), a _ (podkreślnik) zastępuje dokładnie jeden dowolny znak.', tip: 'Przykład: WHERE nazwisko LIKE "Kow%" znajduje wszystkich na "Kow...".' },
        // Sieci (5)
        { id: 'net_1', cat: 'Sieci', q: 'Jakie są domyślne porty protokołów HTTP, HTTPS, FTP, SSH i MySQL?', a: 'HTTP: 80, HTTPS: 443, FTP: 21 (dane 20), SSH: 22, MySQL: 3306.', tip: 'Warto znać też DNS (53), SMTP (25), POP3 (110) i IMAP (143).' },
        { id: 'net_2', cat: 'Sieci', q: 'Co oznaczają kody odpowiedzi HTTP: 200, 301, 403, 404 oraz 500?', a: '200 OK, 301 Permanent Redirect, 403 Forbidden (brak uprawnień), 404 Not Found (nie znaleziono), 500 Internal Server Error (błąd serwera).', tip: '2xx sukces, 3xx przekierowania, 4xx błędy klienta, 5xx błędy serwera.' },
        { id: 'net_3', cat: 'Sieci', q: 'Ile użytecznych adresów hostów ma podsieć z maską /24 (255.255.255.0)?', a: '254 adresy hostów (2^8 - 2 = 254, ponieważ pierwszy adres to adres sieci, a ostatni to adres rozgłoszeniowy broadcast).', tip: 'Wzór na liczbę hostów: 2^(32 - prefiks) - 2.' },
        { id: 'net_4', cat: 'Sieci', q: 'Jaka jest różnica między protokołem TCP a UDP?', a: 'TCP jest połączeniowy i gwarantuje dostarczenie pakietów w kolejności (handshake 3-way), a UDP jest bezpołączeniowy — szybszy, ale bez gwarancji (gry online, DNS, streaming).', tip: 'HTTP i SSH działają na TCP; VoIP i streaming na UDP.' },
        { id: 'net_5', cat: 'Sieci', q: 'Jaka jest kolejność kolorów w standardzie T568B na wtyku RJ-45?', a: 'Biało-pomarańczowy, pomarańczowy, biało-zielony, niebieski, biało-niebieski, zielony, biało-brązowy, brązowy.', tip: 'T568B po obu stronach to kabel prosty (patchcord).' }
      ],

      init(ctx) {
        this._ctx = ctx;
        this.categoriesEl = document.getElementById('fiszki-categories');
        this.progressTextEl = document.getElementById('fiszki-progress-text');
        this.progressFillEl = document.getElementById('fiszki-progress-fill');

        this.stageEl = document.getElementById('fiszka-stage');
        this.flipperEl = document.getElementById('fiszka-flipper');
        this.catBadgeEl = document.getElementById('fiszka-cat-badge');
        this.catBadgeBackEl = document.getElementById('fiszka-cat-badge-back');
        this.indexBadgeEl = document.getElementById('fiszka-index-badge');
        this.masteredPillEl = document.getElementById('fiszka-mastered-pill');
        this.questionEl = document.getElementById('fiszka-question-text');
        this.answerEl = document.getElementById('fiszka-answer-text');
        this.tipEl = document.getElementById('fiszka-tip-box');

        this.btnPrev = document.getElementById('btn-fiszka-prev');
        this.btnNext = document.getElementById('btn-fiszka-next');
        this.btnLater = document.getElementById('btn-fiszka-later');
        this.btnMaster = document.getElementById('btn-fiszka-master');
        this.btnShuffle = document.getElementById('btn-fiszka-shuffle');

        this.loadMastered();
        this.rebuildDeck('all');

        if (this.categoriesEl) {
          this.categoriesEl.addEventListener('click', (e) => {
            const btn = e.target.closest('.filter-pill');
            if (!btn) return;
            const cat = btn.getAttribute('data-cat') || 'all';
            this.categoriesEl.querySelectorAll('.filter-pill').forEach(p => p.classList.toggle('active', p === btn));
            this.rebuildDeck(cat);
          });
        }

        if (this.stageEl) {
          this.stageEl.onclick = () => this.toggleFlip();
        }
        if (this.btnPrev) this.btnPrev.onclick = () => this.move(-1);
        if (this.btnNext) this.btnNext.onclick = () => this.move(1);
        if (this.btnLater) {
          this.btnLater.onclick = () => {
            if (this.deck.length > 1) {
              const [card] = this.deck.splice(this.currentIndex, 1);
              this.deck.push(card);
              if (this.currentIndex >= this.deck.length) this.currentIndex = 0;
            }
            this.isFlipped = false;
            this.render();
            if (this._ctx) this._ctx.showToast('Przeniesiono fiszkę na koniec powtórki.', 'clock');
          };
        }
        if (this.btnMaster) {
          this.btnMaster.onclick = () => this.markCurrentMastered();
        }
        if (this.btnShuffle) {
          this.btnShuffle.onclick = () => {
            for (let i = this.deck.length - 1; i > 0; i--) {
              const j = Math.floor(Math.random() * (i + 1));
              const tmp = this.deck[i];
              this.deck[i] = this.deck[j];
              this.deck[j] = tmp;
            }
            this.currentIndex = 0;
            this.isFlipped = false;
            this.render();
            if (this._ctx) this._ctx.showToast('Potasowano talię fiszek INF.03.', 'refresh');
          };
        }

        document.addEventListener('keydown', (e) => {
          if (!this._ctx || this._ctx.getCurrentTab() !== 'fiszki') return;
          const ae = document.activeElement;
          if (ae && (ae.tagName === 'INPUT' || ae.tagName === 'TEXTAREA' || ae.tagName === 'SELECT')) return;
          if (e.code === 'Space') {
            e.preventDefault();
            this.toggleFlip();
          } else if (e.code === 'ArrowRight') {
            e.preventDefault();
            this.move(1);
          } else if (e.code === 'ArrowLeft') {
            e.preventDefault();
            this.move(-1);
          }
        });

        this.render();
      },

      syncState() {
        this.updateProgressBar();
      },

      loadMastered() {
        try {
          const raw = localStorage.getItem(this.STORAGE_KEY);
          if (raw) {
            const arr = JSON.parse(raw);
            if (Array.isArray(arr)) this.masteredIds = new Set(arr);
          }
        } catch (e) { /* ignore */ }
      },

      saveMastered() {
        try {
          localStorage.setItem(this.STORAGE_KEY, JSON.stringify(Array.from(this.masteredIds)));
        } catch (e) { /* ignore */ }
      },

      rebuildDeck(cat) {
        this.activeCategory = cat;
        this.deck = cat === 'all' ? this.cards.slice() : this.cards.filter(c => c.cat === cat);
        this.currentIndex = 0;
        this.isFlipped = false;
        this.render();
      },

      toggleFlip() {
        this.isFlipped = !this.isFlipped;
        if (this.flipperEl) this.flipperEl.classList.toggle('is-flipped', this.isFlipped);
        if (global.ZsaBridge) global.ZsaBridge.playSound('stamp');
      },

      move(delta) {
        if (this.deck.length === 0) return;
        this.currentIndex = (this.currentIndex + delta + this.deck.length) % this.deck.length;
        this.isFlipped = false;
        this.render();
      },

      markCurrentMastered() {
        const card = this.deck[this.currentIndex];
        if (!card) return;
        const alreadyMastered = this.masteredIds.has(card.id);
        this.masteredIds.add(card.id);
        this.saveMastered();

        if (!alreadyMastered) {
          if (global.ZsaBridge) {
            global.ZsaBridge.send('flashcard_mastered', { cardId: card.id });
            global.ZsaBridge.playSound('coin');
            if (!global.ZsaBridge.isWebView || !global.ZsaBridge.isWebView()) {
              const st = this._ctx ? this._ctx.getState() : null;
              if (st) {
                st.coins += 1;
                st.flashcardsMasteredCount = (st.flashcardsMasteredCount || 0) + 1;
                if (this._ctx.onLocalStateMutated) this._ctx.onLocalStateMutated();
              }
            }
          }
          if (this._ctx) this._ctx.showToast(`Opanowano fiszkę (${card.cat})! +1 ZSA Coin.`, 'coin');
        } else {
          if (this._ctx) this._ctx.showToast('Ta fiszka jest już zaliczona — przechodzę do następnej.', 'check');
        }

        this.move(1);
      },

      updateProgressBar() {
        const total = this.cards.length;
        const mastered = this.masteredIds.size;
        const pct = total > 0 ? Math.round((mastered / total) * 100) : 0;
        if (this.progressTextEl) this.progressTextEl.textContent = `${mastered} / ${total} (${pct}%)`;
        if (this.progressFillEl) this.progressFillEl.style.width = `${pct}%`;
      },

      render() {
        this.updateProgressBar();
        if (this.flipperEl) this.flipperEl.classList.toggle('is-flipped', this.isFlipped);

        const card = this.deck[this.currentIndex];
        if (!card) return;

        const isMastered = this.masteredIds.has(card.id);
        if (this.catBadgeEl) this.catBadgeEl.textContent = card.cat;
        if (this.catBadgeBackEl) this.catBadgeBackEl.textContent = card.cat;
        if (this.indexBadgeEl) this.indexBadgeEl.textContent = `${this.currentIndex + 1} / ${this.deck.length}`;
        if (this.masteredPillEl) this.masteredPillEl.style.display = isMastered ? 'inline-flex' : 'none';
        if (this.questionEl) this.questionEl.textContent = card.q;
        if (this.answerEl) this.answerEl.textContent = card.a;
        if (this.tipEl) this.tipEl.textContent = `Wskazówka CKE: ${card.tip}`;
        if (this.btnMaster) {
          this.btnMaster.innerHTML = isMastered
            ? `${icon('check', 14)} <span>Opanowano (Następna)</span>`
            : `${icon('check-circle', 14)} <span>Umiem (+1 Coin)</span>`;
        }
      }
    },

    // ========================================================================
    // TERMINAL zsa-sh v8 COMMAND EXTENSIONS
    // ========================================================================
    terminalCommands: {
      handle(rawCmd, state, printLine) {
        const parts = rawCmd.trim().toLowerCase().split(/\s+/);
        const main = parts[0];

        if (main === 'haker') {
          printLine('gold', '[SYGNAŁ SZYFROWANY // HAKER M. // KANAŁ 603-X]');
          printLine('system', '  "System ZSA OS 9.2.0 ukrywa rdzeń kontroli na VI piętrze."');
          printLine('system', '  "Gdy zobaczysz zakłóconą zieloną reklamę z moim podpisem — lub kiedy będziesz gotów:"');
          printLine('warning', '  >>> WCIŚNIJ: CTRL + ALT + ENTER (lub wpisz w terminalu: event) <<<');
          if (global.ZsaBridge) global.ZsaBridge.playSound('news_bumper');
          return true;
        }

        if (main === 'terminarz') {
          if (!state.librus || !state.librus.isConnected) {
            printLine('warning', '[TERMINARZ] Librus nie jest połączony. Przejdź do zakładki Plan Lekcji / Librus i zaloguj się.');
            return true;
          }
          const items = (Array.isArray(state.terminarz) ? state.terminarz : []).filter(i => !i.isDone);
          if (items.length === 0) {
            printLine('system', `[TERMINARZ ${state.librus.className || ''}] Brak nadchodzących sprawdzianów i kartkówek.`);
            return true;
          }
          printLine('gold', `=== TERMINARZ (${state.librus.className || 'ZSA'}) — ${items.length} aktywnych ===`);
          items.slice(0, 8).forEach(it => {
            printLine('system', `  [${it.dateIso || '—'}] ${(it.type || 'TEST').toUpperCase()} | ${it.subject} (${it.room || '—'}) — ${it.topic}`);
          });
          return true;
        }

        if (main === 'wymowka') {
          const text = ZsaApps.wymowki.generateRandomText('Pracownia INF.03', 's. 606', 3);
          printLine('gold', '[GENERATOR WYMÓWEK ZSA 9.2.0]:');
          printLine('system', `  "${text}"`);
          if (global.ZsaBridge) global.ZsaBridge.send('excuse_generated', { excuseText: text, broadcastToTv: false });
          return true;
        }

        if (main === 'update') {
          const delay = (state.settings && state.settings.sessionUpdateDelayMinutes) || 10;
          const real = Boolean(state.settings && state.settings.realWindowsRebootOnUpdate);
          if (parts[1] === 'now' || parts[1] === 'demo' || parts[1] === 'start') {
            printLine('warning', '[ZSA UPDATE] Uruchamianie Bardzo Ważnej Aktualizacji ZSA OS 9.2.0 (15s -> BSOD)...');
            if (global.ZsaBridge) global.ZsaBridge.send('trigger_update_prank', {});
          } else {
            printLine('system', '=== ZSA UPDATE ENGINE v9.2.0 ===');
            printLine('system', `  Harmonogram aktualizacji sesji: ${state.settings && state.settings.sessionUpdatePrankEnabled !== false ? `AKTYWNY (po ${delay} min)` : 'WYŁĄCZONY'}`);
            printLine('system', `  Tryb restartu: ${real ? 'PRAWDZIWY RESTART WINDOWS' : 'BEZPIECZNA SYMULACJA UEFI'}`);
            printLine('system', '  Wpisz "update now", aby przetestować procedurę aktualizacji natychmiast.');
          }
          return true;
        }

        if (main === '603') {
          printLine('error', '=== AKTA UTAJNIONE: SALA 603 (VI PIĘTRO AT MANS ŁOMŻA) ===');
          printLine('warning', '  Poziom rygoru: 999% (0.0 dB tolerancji hałasu)');
          printLine('system', '  Nadzorca dzienny: Mister E. (Firewall Akademicki)');
          printLine('system', '  Anomalia po 16:45: Agent P. — Tajny Kult Skrętki Cat 6A i zapytań SELECT *');
          printLine('system', '  Zalecenie: Wyłącz ChatGPT, sprawdź średniki w PHP i nie patrz w bursztynowe światło.');
          return true;
        }

        if (main === 'event') {
          const se = state.secretEvent || {};
          const unlocked = Array.isArray(se.unlockedEndings) ? se.unlockedEndings.length : 0;
          printLine('gold', `[TAJNY EVENT ZSA 9.2.0] Odblokowane zakończenia: ${unlocked} / 4 | Próby: ${se.totalRuns || 0}`);
          printLine('warning', '[OVERRIDING SHELL] Wysyłam sygnał przełamania CTRL+ALT+ENTER...');
          if (global.ZsaBridge) {
            global.ZsaBridge.send('trigger_secret_event', {});
            global.ZsaBridge.playSound('alarm');
          }
          return true;
        }

        return false;
      }
    }
  };

  function escapeHtml(str) {
    if (!str) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#039;');
  }

  global.ZsaApps = ZsaApps;
})(typeof window !== 'undefined' ? window : this);
