'use strict';
(() => {
  const page = document.querySelector('.product-page');
  if (!page) return;

  const thumbs = [...page.querySelectorAll('[data-gallery]')];
  const image = page.querySelector('#main-car-image');
  const count = page.querySelector('[data-gallery-count]');
  let current = 0;
  const select = index => {
    if (!thumbs.length) return;
    current = (index + thumbs.length) % thumbs.length;
    image.src = thumbs[current].dataset.gallery;
    thumbs.forEach((button, n) => button.setAttribute('aria-pressed', String(n === current)));
    if (count) count.textContent = `${current + 1} / ${thumbs.length}`;
  };
  thumbs.forEach((button, n) => button.addEventListener('click', () => select(n)));
  page.querySelectorAll('[data-gallery-step]').forEach(button => {
    button.addEventListener('click', () => select(current + Number(button.dataset.galleryStep)));
  });

  // Use the existing calculator so the initial estimate and submitted results agree.
  const finance = page.querySelector('#finance-form');
  if (finance?.checkValidity()) finance.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

  const links = [...page.querySelectorAll('.detail-tabs a')];
  const sections = links.map(link => page.querySelector(link.getAttribute('href'))).filter(Boolean);
  const activate = id => links.forEach(link => {
    const active = link.hash === `#${id}`;
    link.classList.toggle('is-active', active);
    if (active) link.setAttribute('aria-current', 'location');
    else link.removeAttribute('aria-current');
  });
  links.forEach(link => link.addEventListener('click', () => activate(link.hash.slice(1))));
  if ('IntersectionObserver' in window) {
    const observer = new IntersectionObserver(entries => {
      const visible = entries.filter(entry => entry.isIntersecting);
      if (visible.length) activate(visible.sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top)[0].target.id);
    }, { rootMargin: '-100px 0px -45% 0px', threshold: 0 });
    sections.forEach(section => observer.observe(section));
  }
})();
