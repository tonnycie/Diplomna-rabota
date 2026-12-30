import { useCallback, useEffect, useRef, useState } from 'react';

import type { Adres } from '../../adres';
import { useMenu } from '../../api/navigation';
import { useSiteSettings } from '../../api/settings';
import { IconBurger, IconHeart, IconSearch } from '../icons';
import { KolichkaButon } from './KolichkaButon';
import { VhodProzorche } from './VhodProzorche';
import { CategoryNav } from './CategoryNav';
import { MobileDrawer } from './MobileDrawer';
import { SearchBox } from './SearchBox';
import { TopStrip } from './TopStrip';
import './Header.css';

export function Header({ adres }: { adres: Adres }) {
  const { data: settings } = useSiteSettings();
  const { data: menu } = useMenu();

  const [searchOpen, setSearchOpen] = useState(false);
  const [drawerOpen, setDrawerOpen] = useState(false);

  const burgerRef = useRef<HTMLButtonElement>(null);

  // Прозорецът може да се влачи от телефонна към десктоп ширина. Там няма
  // странично меню, нито разгъната търсачка — затварят се сами.
  useEffect(() => {
    const query = window.matchMedia('(max-width: 860px)');

    function sync(event: MediaQueryListEvent) {
      if (!event.matches) {
        setDrawerOpen(false);
        setSearchOpen(false);
      }
    }

    query.addEventListener('change', sync);
    return () => query.removeEventListener('change', sync);
  }, []);

  const closeDrawer = useCallback(() => {
    setDrawerOpen(false);
    burgerRef.current?.focus();
  }, []);

  const name = settings?.name ?? 'Перо';

  return (
    <>
      <header className={searchOpen ? 'hdr srch-open' : 'hdr'}>
        <TopStrip />

        <div className="midrow wrap">
          <button
            type="button"
            className="burgerbtn"
            aria-label="Отвори менюто"
            aria-expanded={drawerOpen}
            aria-controls="drawer"
            onClick={() => setDrawerOpen((open) => !open)}
            ref={burgerRef}
          >
            <IconBurger />
          </button>

          <div className="logozone">
            <a href="/" className="logo" aria-label={`${name} – начална страница`}>
              {name}.
            </a>
          </div>

          <SearchBox open={searchOpen} onClose={() => setSearchOpen(false)} />

          <div className="headacts">
            <button
              type="button"
              className="sbtn tap"
              aria-label="Отвори търсенето"
              aria-expanded={searchOpen}
              onClick={() => setSearchOpen((open) => !open)}
            >
              <IconSearch size={20} />
            </button>

            {/* Иконката + попъпът за вход (решение 11) живеят заедно:
                кой накъде води и кога има попъп, решава компонентът. */}
            <VhodProzorche adres={adres} />

            <a href="/lyubimi" className="act tap" aria-label="Любими, 2 продукта">
              <span className="iconwrap">
                <IconHeart />
                <span className="badge">2</span>
              </span>
              <span>Любими · 2</span>
            </a>

            <KolichkaButon adres={adres} />
          </div>
        </div>

        {menu && <CategoryNav entries={menu} />}
      </header>

      {menu && (
        <MobileDrawer entries={menu} siteName={name} open={drawerOpen} onClose={closeDrawer} />
      )}
    </>
  );
}