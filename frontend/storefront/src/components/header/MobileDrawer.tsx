import { Fragment, useEffect, useRef, useState } from 'react';

import type { MenuEntry } from '../../api/navigation';
import { IconChevron, IconClose } from '../icons';
import './MobileDrawer.css';

interface MobileDrawerProps {
  entries: MenuEntry[];
  siteName: string;
  open: boolean;
  onClose: () => void;
}

export function MobileDrawer({ entries, siteName, open, onClose }: MobileDrawerProps) {
  const [tab, setTab] = useState<'cat' | 'acc'>('cat');
  const [expanded, setExpanded] = useState<string | null>(null);
  const panelRef = useRef<HTMLElement>(null);
  const closeRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) {
      document.body.classList.remove('drawer-open');
      return;
    }

    // Менюто винаги се отваря на „Категории“ — това е основната задача.
    setTab('cat');
    document.body.classList.add('drawer-open');
    closeRef.current?.focus();

    return () => document.body.classList.remove('drawer-open');
  }, [open]);

  useEffect(() => {
    if (!open) {
      return;
    }

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose();
        return;
      }

      // Фокусът остава вътре в панела, докато е отворен (WCAG 2.4.3).
      if (event.key !== 'Tab') {
        return;
      }

      const panel = panelRef.current;

      if (!panel) {
        return;
      }

      const focusable = Array.from(
        panel.querySelectorAll<HTMLElement>('a[href], button:not([disabled])'),
      ).filter((element) => element.offsetParent !== null);

      if (focusable.length === 0) {
        return;
      }

      const first = focusable[0]!;
      const last = focusable[focusable.length - 1]!;

      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      }
    }

    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  }, [open, onClose]);

  if (!open) {
    return null;
  }

  return (
    <div className="drawer" id="drawer">
      <div className="scrim" onClick={onClose} />

      <aside className="panel" role="dialog" aria-modal="true" aria-label="Меню" ref={panelRef}>
        <div className="panel-top">
          <span className="panel-logo">{siteName}.</span>
          <button type="button" className="panel-close" aria-label="Затвори менюто" onClick={onClose} ref={closeRef}>
            <IconClose size={18} />
          </button>
        </div>

        <div className="dtabs" role="tablist" aria-label="Раздели на менюто">
          <button
            type="button"
            className="dtab"
            role="tab"
            id="dtab-cat"
            aria-controls="dpanel-cat"
            aria-selected={tab === 'cat'}
            onClick={() => setTab('cat')}
          >
            Категории
          </button>
          <button
            type="button"
            className="dtab"
            role="tab"
            id="dtab-acc"
            aria-controls="dpanel-acc"
            aria-selected={tab === 'acc'}
            onClick={() => setTab('acc')}
          >
            Профил
          </button>
        </div>

        <div className="dbody">
          <div id="dpanel-cat" role="tabpanel" aria-labelledby="dtab-cat" hidden={tab !== 'cat'}>
            {entries.map((entry) => {
              const base = `/kategoriya/${entry.id}`;
              const isOpen = expanded === entry.id;

              return (
                <Fragment key={entry.id}>
                  <div className="dcat">
                    {/* името на категорията е ВРЪЗКА, стрелката е отделен бутон —
                        31% от сайтовете правят родителя некликаем (Baymard) */}
                    <a href={base} aria-current={entry.isCurrent ? 'page' : undefined}>
                      {entry.isMarked && <span className="dot" />}
                      {entry.label}
                    </a>

                    {entry.hasPanel && (
                      <button
                        type="button"
                        aria-expanded={isOpen}
                        aria-label={`Покажи подкатегориите на ${entry.label}`}
                        onClick={() => setExpanded(isOpen ? null : entry.id)}
                      >
                        <IconChevron />
                      </button>
                    )}
                  </div>

                  {entry.hasPanel && isOpen && (
                    <div className="dsub">
                      {entry.cards.map((card) => (
                        <a href={base} key={card.name}>
                          {card.name}
                        </a>
                      ))}

                      {entry.columns.map((column) => (
                        <Fragment key={column.title}>
                          <h4>{column.title}</h4>
                          {column.items.map((item) => (
                            <a href={base} key={item}>
                              {item}
                            </a>
                          ))}
                        </Fragment>
                      ))}

                      {entry.quick.length > 0 && (
                        <>
                          <h4>Бързи връзки</h4>
                          {entry.quick.map((item) => (
                            <a href={base} key={item}>
                              {item}
                            </a>
                          ))}
                        </>
                      )}

                      {entry.allLabel && (
                        <a className="all" href={base}>
                          {entry.allLabel} →
                        </a>
                      )}
                    </div>
                  )}
                </Fragment>
              );
            })}
          </div>

          <div id="dpanel-acc" role="tabpanel" aria-labelledby="dtab-acc" hidden={tab !== 'acc'}>
            <div className="dacc">
              <a className="dbtn" href="/vhod">Вход</a>
              <a className="dbtn ghost" href="/registraciya">Създай профил</a>

              <h4>Моят профил</h4>
              <a href="/profil/porachki">Моите поръчки</a>
              <a href="/lyubimi">Любими · 2</a>
              <a href="/profil/adresi">Моите адреси</a>
              <a href="/profil/frakturirane">Данни за фактуриране</a>
              <a href="/profil/nastroyki">Настройки на профила</a>

              <h4>Помощ</h4>
              <a href="/dostavka-i-vrashtane">Доставка и връщане</a>
              <a href="/chesto-zadavani-vaprosi">Често задавани въпроси</a>
              <a href="/kontakti">Контакти</a>
              <a href="/prosledi-porachka">Проследи поръчка</a>
            </div>
          </div>
        </div>
      </aside>
    </div>
  );
}