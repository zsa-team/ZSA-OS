/**
 * ZSA OS 9.0.1 — Animated Commercial Ads Engine (ads.js)
 * 6 templates (incl. cinematic hijacked Haker M. transmission with CTRL+ALT+ENTER hint),
 * non-bypassable circular skip countdown, nonSkippable 10-ad troll mode,
 * isLongExamAd 25s pulsing upsell banner, promoCode copy & market/store/trolling CTA,
 * ad_glitch_burst trigger, ad_hover_pause, and ad_shake support.
 */
(function () {
  'use strict';

  let adId = 'ad_' + Math.floor(Math.random() * 10000);
  let totalSeconds = 15;
  let remainingSeconds = 15;
  let timerInterval = null;
  let counterInterval = null;
  let hijackTimeout = null;
  let hexGlitchInterval = null;
  let toastTimeout = null;
  let isReady = false;
  let isNonSkippable = false;
  let isLongExamAd = false;
  let isPaused = false;
  let activePromoCode = '';
  let activeCtaTarget = 'market';

  const TEMPLATES = ['video_promo', 'flash_sale', 'vip_gold', 'zsa_coffee', 'merch_spotlight', 'hacker_m'];

  const TEMPLATE_META = {
    video_promo: {
      label: 'SPOT WIDEO HD • STUDIO ZSA 9.0.1',
      counterPrefix: 'OGLĄDA TERAZ: ',
      counterBase: 148
    },
    flash_sale: {
      label: 'BŁYSKAWICZNA PROMOCJA • ZSA MARKET',
      counterPrefix: '-40% ROCZNIE • ZOSTAŁO: ',
      counterBase: 7
    },
    vip_gold: {
      label: 'STREFA VIP GOLD • ZSA ULTRA ALL-IN-ONE',
      counterPrefix: 'AKTYWACJE DZIŚ: ',
      counterBase: 64
    },
    zsa_coffee: {
      label: 'SPONSOR BUFETU • ZSA CAFE',
      counterPrefix: 'POZIOM KOFEINY: ',
      counterBase: 995
    },
    merch_spotlight: {
      label: 'SKLEP APLIKACJI • ZSA STORE 9.0.1',
      counterPrefix: 'POBRAŃ DZIŚ: ',
      counterBase: 92
    },
    hacker_m: {
      label: 'PRZECHWYCONY KANAŁ • SYGNAŁ HAKERA M.',
      counterPrefix: 'POZIOM INFILTRACJI: ',
      counterBase: 94
    }
  };

  const defaultAds = [
    {
      template: 'vip_gold',
      topic: 'ZSA ULTRA ALL-IN-ONE',
      heading: 'ZSA ULTRA — All-in-One (Wszystko w Jednej!)',
      body: '10 PC, 25 trollingów/5h, +25% ZSA Coins, wszystko z ZSA MAX oraz ZSendAnywhere PRO i wszystkie przyszłe aplikacje ZSA Store PRO w cenie! Kod ZSA2026 daje -20%.',
      badge: 'NAJLEPSZA OFERTA!',
      tag: 'ZSA OS 9.0.1 • ZSA ULTRA ALL-IN-ONE',
      promoCode: 'ZSA2026',
      ctaTarget: 'market',
      ctaText: 'Aktywuj ULTRA (-40% rocznie)'
    },
    {
      template: 'flash_sale',
      topic: 'ZSA MAX',
      heading: 'ZSA MAX — Immunitet, Windows i Cichy Veyon',
      body: 'Dawniej Ultra: 5 PC, 10 trollingów/5h, 40/tydz., pełny Immunitet, dostęp do Windows, brak blokady Torrentów i Masowy Trolling! Użyj kodu ZSA2026 (-20%).',
      badge: 'ZSA MAX • -40% ROCZNIE',
      tag: 'ZSA OS 9.0.1 • ZSA MAX',
      promoCode: 'ZSA2026',
      ctaTarget: 'market',
      ctaText: 'Sprawdź ZSA MAX'
    },
    {
      template: 'merch_spotlight',
      topic: 'ZSENDANYWHERE PRO',
      heading: 'ZSendAnywhere PRO — Transfer Bez Limitu 150 KB/s',
      body: 'Przesyłaj pliki PC ↔ PC i Telefon ↔ PC kodem 6-cyfrowym lub QR! Tylko 9,99 zł/m (71,88 zł/rok -40%) lub W CENIE ZSA ULTRA All-in-One! Kod ZSA2026.',
      badge: 'ZSA STORE • NOWOŚĆ',
      tag: 'ZSA STORE 9.0.1 • ZSENDANYWHERE PRO',
      promoCode: 'ZSA2026',
      ctaTarget: 'store',
      ctaText: 'Otwórz ZSA Store'
    },
    {
      template: 'video_promo',
      topic: 'ZSA TROLLING',
      heading: 'Centrum Trollingu ZSA 9.0.1',
      body: 'Wyślij znajomemu 1 FPS, Mega-Węża albo Piekielny Plan Lekcji! ZSA MAX (10/5h) lub ZSA ULTRA (25/5h + ALL PCs). Rabat -20% z kodem ZSA2026.',
      badge: 'CENTRUM TROLLINGU',
      tag: 'ZSA OS 9.0.1 • TROLLING ENGINE',
      promoCode: 'ZSA2026',
      ctaTarget: 'trolling',
      ctaText: 'Otwórz Centrum Trollingu'
    },
    {
      template: 'zsa_coffee',
      topic: 'ZSA KAWA',
      heading: 'Kawa ZSA Turbo 9001',
      body: 'Kawa tak mocna, że procesor sam kompiluje projekt INF.03/INF.04 bez ostrzeżeń. A na brak reklam użyj kodu ZSA2026 w ZSA Market!',
      badge: 'HIT BUFETU',
      tag: 'ZSA OS 9.0.1 • ZSA CAFE',
      promoCode: 'ZSA2026',
      ctaTarget: 'market',
      ctaText: 'Przejdź do ZSA Market'
    }
  ];

  const HEX_FOOTERS = [
    '0x603F // BYPASS_MISTER_E_FW // CTRL+ALT+ENTER // PKT_SYNC_ERR',
    '0xDEAD_603 // HAKER_M_ROOT // CTRL+ALT+ENTER // PORT 443 OPEN',
    '0x8001_ZSA // SYGNAŁ_PRZECHWYCONY // CTRL+ALT+ENTER // RUN_ZERO'
  ];

  let currentAd = defaultAds[Math.floor(Math.random() * defaultAds.length)];

  const container = document.getElementById('ad-container');
  const bannerLeftEl = document.getElementById('banner-left');
  const longExamBannerEl = document.getElementById('ad-long-exam-banner');
  const badgeEl = document.getElementById('ad-badge');
  const counterChipEl = document.getElementById('ad-counter-chip');
  const headlineEl = document.getElementById('ad-headline');
  const bodyTextEl = document.getElementById('ad-body-text');
  const promoRowEl = document.getElementById('ad-promo-row');
  const promoChipEl = document.getElementById('ad-promo-chip');
  const promoCodeTextEl = document.getElementById('ad-promo-code-text');
  const ctaBtnEl = document.getElementById('ad-cta-btn');
  const ctaTextEl = document.getElementById('ad-cta-text');
  const tagFooterEl = document.getElementById('ad-tag-footer');
  const templateLabelEl = document.getElementById('ad-template-label');
  const btnSkip = document.getElementById('btn-skip');
  const skipTextEl = document.getElementById('skip-text');
  const ringProgress = document.getElementById('skip-ring-progress');
  const bottomProgress = document.getElementById('ad-timer-progress');
  const btnBuyPremium = document.getElementById('btn-buy-premium');
  const toastEl = document.getElementById('ad-toast');
  const visualWrap = document.getElementById('ad-visual-wrap');
  const keycapCalloutEl = document.getElementById('hacker-keycap-callout');
  const glitchFlashEl = document.getElementById('hacker-glitch-flash');

  const RING_CIRCUMFERENCE = 56.5;

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 14);
    }
    return '';
  }

  function isHackerAd(ad) {
    if (!ad) return false;
    if (String(ad.template || '').toLowerCase() === 'hacker_m') return true;
    if (ad.id && String(ad.id).toLowerCase().startsWith('ad_hacker_')) return true;
    const text = `${ad.topic || ''} ${ad.heading || ''} ${ad.badge || ''}`.toLowerCase();
    return text.includes('haker m') || text.includes('ctrl+alt+enter');
  }

  function inferCtaTarget(ad) {
    if (ad && ad.ctaTarget) {
      const t = String(ad.ctaTarget).toLowerCase();
      if (t === 'trolling' || t === 'troll') return 'trolling';
      return 'market';
    }
    const text = `${(ad && ad.topic) || ''} ${(ad && ad.heading) || ''} ${(ad && ad.body) || ''}`.toLowerCase();
    if (text.includes('troll') || text.includes('mem') || text.includes('1 fps') || text.includes('mega-w')) {
      return 'trolling';
    }
    return 'market';
  }

  function pickTemplate(ad) {
    if (isHackerAd(ad)) return 'hacker_m';
    if (ad && ad.template && TEMPLATES.includes(ad.template)) return ad.template;
    const text = ((ad && (ad.topic || ad.heading || ad.badge)) || '').toLowerCase();
    if (text.includes('kawa') || text.includes('bufet') || text.includes('cafe')) return 'zsa_coffee';
    if (text.includes('vip') || text.includes('premium') || text.includes('ultra')) return 'vip_gold';
    if (text.includes('promoc') || text.includes('sale') || text.includes('okazj') || text.includes('zsa2026')) return 'flash_sale';
    if (text.includes('merch') || text.includes('sklep') || text.includes('market') || text.includes('coins')) return 'merch_spotlight';
    if (text.includes('gra') || text.includes('game') || text.includes('wideo') || text.includes('troll')) return 'video_promo';

    const nonHackerTemplates = TEMPLATES.filter((t) => t !== 'hacker_m');
    const seedStr = String((ad && (ad.id || ad.heading)) || Math.random());
    let hash = 0;
    for (let i = 0; i < seedStr.length; i++) hash = (hash * 31 + seedStr.charCodeAt(i)) | 0;
    return nonHackerTemplates[Math.abs(hash) % nonHackerTemplates.length];
  }

  function getTemplateSvg(tpl) {
    if (tpl === 'hacker_m') {
      return `<svg class="ad-product-svg" viewBox="0 0 80 80" fill="none">
        <rect x="8" y="12" width="64" height="56" rx="6" fill="#030D06" stroke="#22C55E" stroke-width="2.4"/>
        <line x1="8" y1="24" x2="72" y2="24" stroke="#22C55E" stroke-width="1.5" opacity="0.6"/>
        <circle cx="16" cy="18" r="2.2" fill="#EF4444"/>
        <circle cx="24" cy="18" r="2.2" fill="#F59E0B"/>
        <circle cx="32" cy="18" r="2.2" fill="#22C55E"/>
        <polyline points="18,36 27,43 18,50" stroke="#4ADE80" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round"/>
        <line x1="33" y1="50" x2="54" y2="50" stroke="#EF4444" stroke-width="2.8" stroke-linecap="round"/>
        <text x="40" y="62" text-anchor="middle" font-family="Consolas, monospace" font-size="8" font-weight="800" fill="#4ADE80">HAKER M.</text>
      </svg>`;
    }
    if (tpl === 'zsa_coffee') {
      return `<svg class="ad-product-svg" viewBox="0 0 80 80" fill="none">
        <path d="M18 30h34v24c0 7-5 12-12 12H30c-7 0-12-5-12-12V30z" fill="#1C120C" stroke="#F97316" stroke-width="2.5"/>
        <path d="M52 36h6a6 6 0 0 1 6 6v4a6 6 0 0 1-6 6h-6" stroke="#F97316" stroke-width="2.5"/>
        <path d="M27 22c0-5 5-5 5-10M36 22c0-5 5-5 5-10M45 22c0-5 5-5 5-10" stroke="#FB923C" stroke-width="2" stroke-linecap="round"/>
        <circle cx="35" cy="48" r="7" fill="#F97316"/>
        <text x="35" y="51" text-anchor="middle" font-size="7" font-weight="800" fill="#090C13">ZSA</text>
      </svg>`;
    }
    if (tpl === 'video_promo') {
      return `<svg class="ad-product-svg" viewBox="0 0 80 80" fill="none">
        <rect x="12" y="18" width="56" height="44" rx="8" fill="#0E131E" stroke="#38BDF8" stroke-width="2.5"/>
        <polygon points="34,30 54,40 34,50" fill="#F97316" stroke="#F1F5F9" stroke-width="1.5" stroke-linejoin="round"/>
        <circle cx="22" cy="26" r="3" fill="#EF4444"/>
        <rect x="18" y="54" width="44" height="3" rx="1.5" fill="rgba(56,189,248,0.28)"/>
        <rect x="18" y="54" width="26" height="3" rx="1.5" fill="#38BDF8"/>
      </svg>`;
    }
    if (tpl === 'flash_sale') {
      return `<svg class="ad-product-svg" viewBox="0 0 80 80" fill="none">
        <polygon points="44,10 18,44 38,44 34,70 62,34 42,34" fill="#EF4444" stroke="#FACC15" stroke-width="2.5" stroke-linejoin="round"/>
      </svg>`;
    }
    if (tpl === 'merch_spotlight') {
      return `<svg class="ad-product-svg" viewBox="0 0 80 80" fill="none">
        <path d="M20 26h40l-4 34H24L20 26z" fill="#171026" stroke="#A855F7" stroke-width="2.5"/>
        <path d="M29 26v-8a11 11 0 0 1 22 0v8" stroke="#E9D5FF" stroke-width="2.5" stroke-linecap="round"/>
        <polygon points="40,35 43,43 52,43 45,48 47,56 40,51 33,56 35,48 28,43 37,43" fill="#EAB308"/>
      </svg>`;
    }
    return `<svg class="ad-product-svg" viewBox="0 0 80 80" fill="none">
      <rect x="12" y="20" width="56" height="40" rx="7" fill="#13100B" stroke="#EAB308" stroke-width="2.5"/>
      <rect x="12" y="30" width="56" height="8" fill="#EAB308" opacity="0.22"/>
      <circle cx="26" cy="48" r="5" fill="#F97316"/>
      <circle cx="33" cy="48" r="5" fill="#EAB308" opacity="0.85"/>
      <text x="46" y="51" font-size="9" font-weight="800" fill="#FACC15">VIP</text>
    </svg>`;
  }

  function clearHackerTimers() {
    if (hijackTimeout) {
      clearTimeout(hijackTimeout);
      hijackTimeout = null;
    }
    if (hexGlitchInterval) {
      clearInterval(hexGlitchInterval);
      hexGlitchInterval = null;
    }
  }

  function startBadgeCounter(tpl) {
    if (counterInterval) clearInterval(counterInterval);
    const meta = TEMPLATE_META[tpl] || TEMPLATE_META.vip_gold;
    let val = meta.counterBase;
    const renderChip = () => {
      if (!counterChipEl) return;
      counterChipEl.textContent = (tpl === 'zsa_coffee' || tpl === 'hacker_m')
        ? `${meta.counterPrefix}${val}%`
        : `${meta.counterPrefix}${val}`;
    };
    renderChip();
    counterInterval = setInterval(() => {
      if (tpl === 'flash_sale' || tpl === 'merch_spotlight') {
        val = Math.max(1, val - (Math.random() > 0.65 ? 1 : 0));
      } else if (tpl === 'hacker_m') {
        val = 92 + Math.floor(Math.random() * 8);
      } else {
        val += Math.floor(Math.random() * 3);
      }
      renderChip();
    }, tpl === 'hacker_m' ? 750 : 2600);
  }

  function renderPromoAndCta(tpl, adData) {
    if (!promoRowEl) return;

    if (tpl === 'hacker_m') {
      promoRowEl.classList.add('hidden');
      return;
    }

    activePromoCode = String(adData.promoCode || (isLongExamAd ? 'ZSA2026' : '')).trim();
    activeCtaTarget = inferCtaTarget(adData);
    const ctaLabel = adData.ctaText || (activeCtaTarget === 'trolling' ? 'Otwórz Centrum Trollingu' : 'Przejdź do ZSA Market');
    const showCta = Boolean(adData.ctaText || adData.ctaTarget || activePromoCode || isLongExamAd);

    if (promoChipEl && promoCodeTextEl) {
      if (activePromoCode) {
        promoCodeTextEl.textContent = `KOD: ${activePromoCode}`;
        promoChipEl.classList.remove('hidden');
      } else {
        promoChipEl.classList.add('hidden');
      }
    }

    if (ctaBtnEl && ctaTextEl) {
      if (showCta) {
        ctaTextEl.textContent = ctaLabel;
        ctaBtnEl.classList.remove('hidden');
      } else {
        ctaBtnEl.classList.add('hidden');
      }
    }

    promoRowEl.classList.toggle('hidden', !(activePromoCode || showCta));
  }

  function renderVisualTemplate(tpl, adData) {
    if (container) {
      TEMPLATES.forEach((t) => container.classList.remove('tpl-' + t));
      container.classList.remove('glitch-active');
      container.classList.add('tpl-' + tpl);
    }

    const meta = TEMPLATE_META[tpl] || TEMPLATE_META.vip_gold;
    if (templateLabelEl) {
      templateLabelEl.textContent = isNonSkippable
        ? 'REKLAMA OBOWIĄZKOWA (NIEPOMIJALNA) • ZSA TROLLING'
        : (isLongExamAd ? 'REKLAMA EGZAMINACYJNA 25s • ZSA ADS 9.0.1' : meta.label);
    }
    if (badgeEl) badgeEl.textContent = adData.badge || 'REKLAMA ZSA';
    if (headlineEl) {
      const headText = adData.heading || 'ZSA OS 9.0.1';
      headlineEl.textContent = headText;
      headlineEl.setAttribute('data-text', headText);
    }
    if (bodyTextEl) bodyTextEl.textContent = adData.body || adData.text || 'Obejrzyj reklamę do końca.';
    if (tagFooterEl) tagFooterEl.textContent = adData.tag || adData.topic || 'ZSA OS 9.0.1 • WSZYSTKO MOŻLIWE';
    if (visualWrap) visualWrap.innerHTML = getTemplateSvg(tpl);

    if (longExamBannerEl) {
      longExamBannerEl.classList.toggle('hidden', !isLongExamAd || tpl === 'hacker_m');
    }

    if (tpl === 'hacker_m') {
      if (container) container.classList.add('glitch-active');
      if (keycapCalloutEl) keycapCalloutEl.classList.remove('hidden');
      if (bannerLeftEl) {
        bannerLeftEl.innerHTML = `<span class="banner-crown" style="color:#EF4444">${icon('terminal', 14)}</span><span>TRANSMISJA PRZECHWYCONA • <strong>HAKER M.</strong> // BYPASS</span>`;
      }
      if (btnBuyPremium) btnBuyPremium.textContent = 'BLOKADA';
    } else {
      if (keycapCalloutEl) keycapCalloutEl.classList.add('hidden');
      if (bannerLeftEl) {
        bannerLeftEl.innerHTML = `<span class="banner-crown">${icon('crown', 14)}</span><span>Zero reklam + ZSendAnywhere PRO? Wybierz <strong>ZSA ULTRA All-in-One</strong> (kod <strong>ZSA2026</strong>)</span>`;
      }
      if (btnBuyPremium) btnBuyPremium.textContent = 'Sprawdź plany';
    }

    renderPromoAndCta(tpl, adData);
    startBadgeCounter(tpl);
  }

  function triggerHackerHijack(hackerAdData) {
    if (glitchFlashEl) {
      glitchFlashEl.classList.remove('burst');
      void glitchFlashEl.offsetWidth;
      glitchFlashEl.classList.add('burst');
    }

    if (window.ZsaBridge) {
      window.ZsaBridge.send('ad_glitch_burst', {});
      window.ZsaBridge.playSound('fail');
    }

    const mergedHacker = Object.assign({
      badge: 'SYGNAŁ PRZECHWYCONY',
      heading: 'HAKER M. // SŁYSZYSZ MNIE?',
      body: 'ZSA OS 9.0.1 ukrywa rdzeń sali 603. Wciśnij CTRL + ALT + ENTER z dowolnego ekranu, zanim zamkną połączenie.',
      tag: HEX_FOOTERS[0]
    }, hackerAdData);

    renderVisualTemplate('hacker_m', mergedHacker);

    let hexIdx = 0;
    hexGlitchInterval = setInterval(() => {
      hexIdx = (hexIdx + 1) % HEX_FOOTERS.length;
      if (tagFooterEl) {
        tagFooterEl.textContent = HEX_FOOTERS[hexIdx];
      }
    }, 1450);
  }

  function applyAd(ad) {
    if (!ad) return;
    clearHackerTimers();
    currentAd = Object.assign({}, currentAd, ad);
    if (ad.id) adId = ad.id;

    const tpl = pickTemplate(currentAd);

    if (tpl === 'hacker_m') {
      renderVisualTemplate('vip_gold', {
        badge: 'OFERTA SPECJALNA',
        heading: 'ZSA ULTRA All-in-One — Promocja Dnia',
        body: 'Aktywuj pełny pakiet ucznia AT MANS z ZSA MAX i ZSendAnywhere PRO bez zakłóceń...',
        tag: 'ZSA OS 9.0.1 • PAKIET SZKOLNY'
      });

      hijackTimeout = setTimeout(() => {
        triggerHackerHijack(currentAd);
      }, 1800);
      return;
    }

    renderVisualTemplate(tpl, currentAd);
  }

  function showToast(message) {
    if (!toastEl) return;
    if (toastTimeout) clearTimeout(toastTimeout);
    toastEl.textContent = message || `Nie tak szybko! Obejrzyj reklamę do końca ${totalSeconds}s.`;
    toastEl.classList.add('visible');
    toastTimeout = setTimeout(() => toastEl.classList.remove('visible'), 2600);
  }

  function triggerShake() {
    if (!container) return;
    container.style.animation = 'none';
    void container.offsetWidth;
    container.style.animation = 'zsa-shake 0.45s ease';
    setTimeout(() => { container.style.animation = ''; }, 500);

    if (window.ZsaBridge) window.ZsaBridge.playSound('fail');
  }

  function renderSkipLabel() {
    if (!skipTextEl) return;
    if (isReady) {
      skipTextEl.innerHTML = isNonSkippable ? '<strong>Zamknij reklamę</strong>' : '<strong>Pomiń reklamę</strong>';
      return;
    }
    if (isPaused) {
      skipTextEl.textContent = `Wstrzymano (${remainingSeconds}s)...`;
      return;
    }
    skipTextEl.textContent = isNonSkippable
      ? `Niepomijalna (${remainingSeconds}s)...`
      : `Pomiń za ${remainingSeconds}s...`;
  }

  function resetCountdown(seconds) {
    if (timerInterval) clearInterval(timerInterval);
    isReady = false;
    isPaused = false;
    totalSeconds = Math.max(5, Number(seconds) || 15);
    remainingSeconds = totalSeconds;

    if (btnSkip) {
      btnSkip.classList.remove('ready');
      btnSkip.classList.toggle('non-skippable', isNonSkippable);
    }
    renderSkipLabel();
    if (ringProgress) {
      ringProgress.style.strokeDashoffset = String(RING_CIRCUMFERENCE);
      ringProgress.style.stroke = '';
    }
    if (bottomProgress) bottomProgress.style.width = '0%';

    timerInterval = setInterval(updateTimer, 1000);
  }

  function updateTimer() {
    if (isPaused || isReady) return;
    if (remainingSeconds > 0) {
      remainingSeconds--;
      const progressRatio = (totalSeconds - remainingSeconds) / totalSeconds;

      if (ringProgress) {
        ringProgress.style.strokeDashoffset = String(RING_CIRCUMFERENCE * (1 - progressRatio));
      }
      if (bottomProgress) {
        bottomProgress.style.width = (progressRatio * 100) + '%';
      }

      if (remainingSeconds > 0) {
        renderSkipLabel();
      } else {
        markReady();
      }
    }
  }

  function finishAndClose() {
    clearHackerTimers();
    if (window.ZsaBridge) {
      window.ZsaBridge.send('ad_skipped', { id: adId, watchedSeconds: totalSeconds, nonSkippable: isNonSkippable });
      window.ZsaBridge.send('close_window', {});
    }
    try { window.close(); } catch (e) {}
  }

  function markReady() {
    if (isReady) return;
    isReady = true;
    if (timerInterval) clearInterval(timerInterval);

    if (btnSkip) {
      btnSkip.classList.remove('non-skippable');
      btnSkip.classList.add('ready');
    }
    renderSkipLabel();
    if (ringProgress) {
      ringProgress.style.strokeDashoffset = '0';
      ringProgress.style.stroke = '#22C55E';
    }
    if (bottomProgress) bottomProgress.style.width = '100%';
    if (window.ZsaBridge) window.ZsaBridge.playSound('pass');

    // In non-skippable 10-ad troll barrage, auto-advance smoothly after completion
    if (isNonSkippable) {
      setTimeout(finishAndClose, 550);
    }
  }

  function onSkipClick() {
    if (!isReady) {
      triggerShake();
      showToast(
        isNonSkippable
          ? `Reklama niepomijalna! Obejrzyj jeszcze ${remainingSeconds}s (ZSA Trolling).`
          : `Nie tak szybko! Pozostało jeszcze ${remainingSeconds}s reklamy.`
      );
      if (window.ZsaBridge) {
        window.ZsaBridge.send('ad_early_close', { id: adId, remainingSeconds: remainingSeconds });
      }
      return;
    }

    finishAndClose();
  }

  if (btnSkip) btnSkip.addEventListener('click', onSkipClick);

  if (btnBuyPremium) {
    btnBuyPremium.addEventListener('click', () => {
      if (window.ZsaBridge) window.ZsaBridge.send('open_app', { app: 'market' });
    });
  }

  if (ctaBtnEl) {
    ctaBtnEl.addEventListener('click', () => {
      if (window.ZsaBridge) {
        window.ZsaBridge.send('open_app', { app: activeCtaTarget || 'market' });
      }
    });
  }

  if (promoChipEl) {
    promoChipEl.addEventListener('click', () => {
      if (!activePromoCode) return;
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(activePromoCode).catch(() => {});
      }
      showToast(`Skopiowano kod promocyjny: ${activePromoCode} (-20% w ZSA Market!)`);
    });
  }

  window.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' || e.key === 'Esc') {
      e.preventDefault();
      onSkipClick();
    }
  });

  if (window.ZsaBridge) {
    window.ZsaBridge.on('ad_init', (payload) => {
      if (!payload) return;
      isNonSkippable = payload.nonSkippable === true;
      isLongExamAd = payload.isLongExamAd === true;
      const hacker = isHackerAd(payload);
      const defaultSecs = isLongExamAd ? 25 : (hacker ? 10 : 15);
      const targetSkip = (typeof payload.skipSeconds === 'number' && payload.skipSeconds > 0)
        ? payload.skipSeconds
        : defaultSecs;
      resetCountdown(targetSkip);
      applyAd(payload);
    });

    window.ZsaBridge.on('ad_shake', () => {
      triggerShake();
      showToast('Oglądaj uważnie! Reklama wspiera rozwój ZSA OS 9.0.1.');
    });

    window.ZsaBridge.on('ad_hover_pause', (payload) => {
      isPaused = Boolean(payload && payload.paused);
      renderSkipLabel();
    });
  }

  if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
  applyAd(currentAd);
  resetCountdown(totalSeconds);
})();
