import { useEffect, useRef, useState } from 'react';

import type { MenuEntry } from '../../api/navigation';
import { MegaMenu } from './MegaMenu';

/* Задържане 350 ms при отваряне и 300 ms при затваряне. Без него менюто
   „подскача“ при всяко преминаване с мишката — най-честата грешка според
   Baymard. Фокусът отваря веднага: с клавиатура няма „случайно минаване“. */
const OPEN_DELAY = 350;
const CLOSE_DELAY = 300;

export function CategoryNav({ entries }: { entries: MenuEntry[] }) {
  const [openId, setOpenId] = useState<string | null>(null);
  const openTimer = useRef<number | undefined>(undefined);
  const closeTimer = useRef<number | undefined>(undefined);
  const scrollRef = useRef<HTMLDivElement>(null);

  function clearTimers() {
    window.clearTimeout(openTimer.current);
    window.clearTimeout(closeTimer.current);
  }

  function scheduleOpen(id: string) {
    window.clearTimeout(closeTimer.current);
    openTimer.current = window.setTimeout(() => setOpenId(id), OPEN_DELAY);
  }

  function scheduleClose() {
    window.clearTimeout(openTimer.current);
    closeTimer.current = window.setTimeout(() => setOpenId(null), CLOSE_DELAY);
  }

  function openNow(id: string) {
    clearTimers();
    setOpenId(id);
  }

  // Escape затваря; излизането с Tab извън хедъра също.
  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        clearTimers();
        setOpenId(null);
      }
    }

    function onFocusIn(event: FocusEvent) {
      const target = event.target as HTMLElement | null;

      if (target && !target.closest('header')) {
        clearTimers();
        setOpenId(null);
      }
    }

    document.addEventListener('keydown', onKeyDown);
    document.addEventListener('focusin', onFocusIn);

    return () => {
      document.removeEventListener('keydown', onKeyDown);
      document.removeEventListener('focusin', onFocusIn);
      clearTimers();
    };
  }, []);

  // Ако лентата се плъзга, текущата категория се показва първа — иначе
  // потребителят не вижда къде се намира.
  useEffect(() => {
    const box = scrollRef.current;

    if (!box) {
      return;
    }

    function reveal() {
      const current = box!.querySelector<HTMLElement>('[aria-current="page"]');

      if (!current || box!.scrollWidth <= box!.clientWidth + 1) {
        return;
      }

      const item = current.getBoundingClientRect();
      const bounds = box!.getBoundingClientRect();
      box!.scrollLeft += item.left - bounds.left - (bounds.width - item.width) / 2;
    }

    reveal();
    window.addEventListener('resize', reveal);

    return () => window.removeEventListener('resize', reveal);
  }, [entries]);

  return (
    <>
      <div className="catrow">
        <div className="catscroll" ref={scrollRef}>
          <nav className="catnav" aria-label="Категории">
            {entries.map((entry) => (
              <a
                key={entry.id}
                id={`cat-${entry.id}`}
                className="catlink"
                href={`/kategoriya/${entry.id}`}
                aria-current={entry.isCurrent ? 'page' : undefined}
                aria-haspopup={entry.hasPanel ? true : undefined}
                aria-expanded={entry.hasPanel ? openId === entry.id : undefined}
                aria-controls={entry.hasPanel ? `mega-${entry.id}` : undefined}
                onMouseEnter={entry.hasPanel ? () => scheduleOpen(entry.id) : undefined}
                onMouseLeave={entry.hasPanel ? scheduleClose : undefined}
                onFocus={entry.hasPanel ? () => openNow(entry.id) : undefined}
              >
                {entry.isMarked && <span className="dot" />}
                {entry.label}
              </a>
            ))}
          </nav>
        </div>
      </div>

      <div className="megahost">
        {entries
          .filter((entry) => entry.hasPanel)
          .map((entry) => (
            <MegaMenu
              key={entry.id}
              entry={entry}
              open={openId === entry.id}
              onMouseEnter={() => window.clearTimeout(closeTimer.current)}
              onMouseLeave={scheduleClose}
            />
          ))}
      </div>
    </>
  );
}