/** Fades an element in when it scrolls into view. Respects reduced-motion through CSS. */
export function reveal(node: HTMLElement) {
  if (typeof IntersectionObserver === 'undefined') return {};
  node.classList.add('ad-reveal');
  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (entry.isIntersecting) {
          node.classList.add('is-visible');
          observer.disconnect();
        }
      }
    },
    { rootMargin: '0px 0px -10% 0px' }
  );
  observer.observe(node);
  return { destroy: () => observer.disconnect() };
}
