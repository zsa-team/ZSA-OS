/**
 * ZSA OS 9.4.1 — Przeglądarka ZSA Net 9.4.1 Start Portal (browser.js)
 * DuckDuckGo/Google search, quick bookmarks, Free-tier ad slots + promo ZSA2026,
 * auto-switches to ad-free VIP TURBO layout when state.isPremium === true.
 */
(function () {
  'use strict';

  const BOOKMARKS = [
    { name: 'Librus', host: 'portal.librus.pl', url: 'https://portal.librus.pl', icon: 'dziennik' },
    { name: 'ZSA MANS Łomża', host: 'mans.edu.pl', url: 'https://mans.edu.pl', icon: 'graduation' },
    { name: 'Wikipedia', host: 'pl.wikipedia.org', url: 'https://pl.wikipedia.org', icon: 'book' },
    { name: 'CKE INF.03', host: 'cke.gov.pl', url: 'https://cke.gov.pl', icon: 'file-code' },
    { name: 'GitHub', host: 'github.com', url: 'https://github.com', icon: 'code' }
  ];

  const DEFAULT_SPONSORS = [
    {
      badge: 'OFERTA ROCZNA -40%',
      heading: 'ZSA Premium 9.4.1 — Koniec z 56 kbps!',
      body: 'Wyłącz reklamy w ZSA Net, przyspiesz otwieranie plików bez SpeedThrottle i usuń trolling w egzaminach INF.03/INF.04.',
      meta: 'KOD RABATOWY: ZSA2026 (-20%)',
      ctaText: 'Kup Premium (-40%)',
      ctaTarget: 'market'
    },
    {
      badge: 'ZSA OS',
      heading: 'Centrum Trollingu + 20 Memów',
      body: 'Wyślij znajomemu tryb 1 FPS, Mega-Węża albo Piekielny Plan Lekcji (20 lekcji dziennie). ZSA ULTRA daje pełny immunitet!',
      meta: 'PAKIETY OD 100 ZSA COINS',
      ctaText: 'Otwórz Centrum Trollingu',
      ctaTarget: 'trolling'
    }
  ];

  const PROMOTED_TILES = [
    {
      title: 'ZSA Market & Plany Premium',
      desc: 'Plan Roczny -40%, kod ZSA2026 i pakiety ZSA Coins.',
      icon: 'crown',
      app: 'market'
    },
    {
      title: 'Centrum Trollingu 9.4.1',
      desc: '12 trybów trollingu + 20 autorskich memów ZSA.',
      icon: 'flame',
      app: 'trolling'
    },
    {
      title: 'ZSA ULTRA — Pełny Immunitet',
      desc: 'Wyjście do Windows, 5 urządzeń i zero blokady Torrent.',
      icon: 'shield-check',
      app: 'market'
    },
    {
      title: 'ZSA 24 Live • Bufet AT MANS',
      desc: 'Sprawdź kurs pączka z różą i status Sali 603 na żywo.',
      icon: 'tv',
      app: 'tv'
    }
  ];

  const state = {
    engine: 'ddg',
    isPremium: false,
    sponsors: DEFAULT_SPONSORS.slice()
  };

  const dom = {
    searchForm: document.getElementById('search-form'),
    searchInput: document.getElementById('search-input'),
    engineTabs: document.querySelectorAll('.engine-tab'),
    bookmarksGrid: document.getElementById('bookmarks-grid'),
    promotedGrid: document.getElementById('promoted-tiles-grid'),
    sponsorLeft: document.getElementById('sponsor-slot-left'),
    sponsorRight: document.getElementById('sponsor-slot-right'),
    tierPillText: document.getElementById('tier-pill-text'),
    vipTurboPanel: document.getElementById('vip-turbo-panel'),
    btnTopUpgrade: document.getElementById('btn-top-upgrade'),
    btnCopyPromo: document.getElementById('btn-copy-promo'),
    toast: document.getElementById('portal-toast')
  };

  let toastTimer = null;

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 18);
    }
    return '';
  }

  function escapeHtml(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function showToast(msg) {
    if (!dom.toast) return;
    if (toastTimer) clearTimeout(toastTimer);
    dom.toast.textContent = msg;
    dom.toast.classList.add('visible');
    toastTimer = setTimeout(() => dom.toast.classList.remove('visible'), 2400);
  }

  function navigateTo(url, searchQuery) {
    if (!url) return;
    if (window.ZsaBridge && typeof window.ZsaBridge.send === 'function') {
      window.ZsaBridge.send('browser_navigate', { url: url, query: searchQuery || '' });
    }
    // Always navigate directly inside the WebView/browser tab as well
    window.location.href = url;
  }

  function openZsaApp(appName) {
    if (window.ZsaBridge && typeof window.ZsaBridge.send === 'function') {
      window.ZsaBridge.send('open_app', { app: appName || 'market' });
    }
  }

  function buildSearchUrl(rawInput) {
    const query = String(rawInput || '').trim();
    if (!query) return '';

    if (/^https?:\/\//i.test(query)) {
      return query;
    }
    if (/^[a-z0-9-]+(\.[a-z]{2,})(\/.*)?$/i.test(query) && !query.includes(' ')) {
      return 'https://' + query;
    }

    const encoded = encodeURIComponent(query);
    if (state.engine === 'google') {
      return `https://www.google.com/search?q=${encoded}`;
    }
    return `https://duckduckgo.com/?q=${encoded}`;
  }

  function renderBookmarks() {
    if (!dom.bookmarksGrid) return;
    dom.bookmarksGrid.innerHTML = BOOKMARKS.map((bm) => `
      <button type="button" class="bookmark-tile" data-url="${escapeHtml(bm.url)}">
        <span class="bookmark-icon-box">${icon(bm.icon, 20)}</span>
        <span class="bookmark-name">${escapeHtml(bm.name)}</span>
        <span class="bookmark-host">${escapeHtml(bm.host)}</span>
      </button>
    `).join('');

    dom.bookmarksGrid.querySelectorAll('.bookmark-tile').forEach((btn) => {
      btn.addEventListener('click', () => navigateTo(btn.dataset.url));
    });
  }

  function renderPromotedTiles() {
    if (!dom.promotedGrid) return;
    dom.promotedGrid.innerHTML = PROMOTED_TILES.map((tile) => `
      <button type="button" class="promoted-tile" data-app="${escapeHtml(tile.app)}">
        <span class="promoted-tile-icon">${icon(tile.icon, 19)}</span>
        <div class="promoted-tile-body">
          <div class="promoted-tile-title">${escapeHtml(tile.title)}</div>
          <div class="promoted-tile-desc">${escapeHtml(tile.desc)}</div>
        </div>
        <span style="color:var(--zsa-gold-light)">${icon('arrow-right', 15)}</span>
      </button>
    `).join('');

    dom.promotedGrid.querySelectorAll('.promoted-tile').forEach((btn) => {
      btn.addEventListener('click', () => openZsaApp(btn.dataset.app));
    });
  }

  function renderSponsorCardHtml(slot) {
    const badge = slot.badge || 'SPONSOR ZSA';
    const heading = slot.heading || slot.title || 'ZSA Premium 9.4.1';
    const body = slot.body || slot.text || 'Aktywuj ZSA Premium i korzystaj bez reklam.';
    const meta = slot.meta || (slot.promoCode ? `KOD: ${slot.promoCode}` : 'AT MANS');
    const ctaText = slot.ctaText || 'Sprawdź ofertę';
    const ctaTarget = slot.ctaTarget || 'market';

    return `
      <div class="sponsor-card">
        <span class="sponsor-badge">${escapeHtml(badge)}</span>
        <h3 class="sponsor-title">${escapeHtml(heading)}</h3>
        <p class="sponsor-body">${escapeHtml(body)}</p>
        <div class="sponsor-meta">${escapeHtml(meta)}</div>
        <button type="button" class="zsa-btn zsa-btn-gold sponsor-btn" data-app="${escapeHtml(ctaTarget)}">
          <span>${escapeHtml(ctaText)}</span>
          ${icon('arrow-right', 14)}
        </button>
      </div>
    `;
  }

  function renderSponsors() {
    const leftSlot = state.sponsors[0] || DEFAULT_SPONSORS[0];
    const rightSlot = state.sponsors[1] || DEFAULT_SPONSORS[1];

    if (dom.sponsorLeft) {
      dom.sponsorLeft.innerHTML = renderSponsorCardHtml(leftSlot);
      dom.sponsorLeft.querySelectorAll('.sponsor-btn').forEach((b) => {
        b.addEventListener('click', () => openZsaApp(b.dataset.app));
      });
    }

    if (dom.sponsorRight) {
      dom.sponsorRight.innerHTML = renderSponsorCardHtml(rightSlot);
      dom.sponsorRight.querySelectorAll('.sponsor-btn').forEach((b) => {
        b.addEventListener('click', () => openZsaApp(b.dataset.app));
      });
    }
  }

  function applyPremiumState(isPrem) {
    state.isPremium = Boolean(isPrem);
    document.body.classList.toggle('vip-turbo', state.isPremium);

    if (dom.vipTurboPanel) {
      dom.vipTurboPanel.classList.toggle('hidden', !state.isPremium);
    }

    if (dom.tierPillText) {
      dom.tierPillText.textContent = state.isPremium
        ? 'Tryb Turbo'
        : '56 kb/s';
    }
  }

  function detectPremium(payload) {
    if (!payload || typeof payload !== 'object') return null;
    if (typeof payload.isPremium === 'boolean') return payload.isPremium;
    if (typeof payload.isUltra === 'boolean' && payload.isUltra) return true;
    const tier = String(payload.planTier || payload.tier || payload.planId || '').toLowerCase();
    if (tier.includes('monthly') || tier.includes('annual') || tier.includes('premium') || tier.includes('ultra') || tier === 'vip') return true;
    if (tier === 'free') return false;
    return null;
  }

  function applySponsorPayload(payload) {
    if (!payload) return;
    const list = Array.isArray(payload) ? payload : (Array.isArray(payload.slots) ? payload.slots : payload.ads);
    if (Array.isArray(list) && list.length > 0) {
      state.sponsors = list.slice(0, 2);
      renderSponsors();
    }
    const prem = detectPremium(payload);
    if (prem !== null) applyPremiumState(prem);
  }

  function initEvents() {
    dom.engineTabs.forEach((tab) => {
      tab.addEventListener('click', () => {
        dom.engineTabs.forEach((t) => t.classList.remove('active'));
        tab.classList.add('active');
        state.engine = tab.dataset.engine === 'google' ? 'google' : 'ddg';
      });
    });

    if (dom.searchForm) {
      dom.searchForm.addEventListener('submit', (e) => {
        e.preventDefault();
        const raw = dom.searchInput ? String(dom.searchInput.value || '').trim() : '';
        const url = buildSearchUrl(raw);
        if (url) navigateTo(url, raw);
      });
    }

    if (dom.btnTopUpgrade) {
      dom.btnTopUpgrade.addEventListener('click', () => openZsaApp('market'));
    }

    if (dom.btnCopyPromo) {
      dom.btnCopyPromo.addEventListener('click', () => {
        if (navigator.clipboard && navigator.clipboard.writeText) {
          navigator.clipboard.writeText('ZSA2026').catch(() => {});
        }
        showToast('Skopiowano kod ZSA2026 (-20% w ZSA Market)!');
      });
    }

    if (window.ZsaBridge) {
      window.ZsaBridge.on('state_update', (payload) => {
        const prem = detectPremium(payload);
        if (prem !== null) applyPremiumState(prem);
      });
      window.ZsaBridge.on('browser_init', (payload) => {
        applySponsorPayload(payload);
      });
      window.ZsaBridge.on('ad_slots', (payload) => {
        applySponsorPayload(payload);
      });
    }
  }

  document.addEventListener('DOMContentLoaded', () => {
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
    renderBookmarks();
    renderPromotedTiles();
    renderSponsors();
    applyPremiumState(false);
    initEvents();
  });
})();
