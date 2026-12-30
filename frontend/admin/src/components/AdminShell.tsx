import { Suspense, useState } from 'react';
import { Link, NavLink, Outlet } from 'react-router';

import { useAuth } from '../auth/AuthProvider';
import { NAVIGATION } from '../navigation';
import type { NavItem } from '../navigation';
import { EtiketVMenyuto } from './EtiketVMenyuto';
import { KachvaneProvider } from './KachvaneProvider';
import { MenyuGrupa } from './MenyuGrupa';
import './AdminShell.css';

export function AdminShell() {
  const { user, logout, hasPolicy } = useAuth();
  const [navOpen, setNavOpen] = useState(false);

  // Рекурсивно: `MenyuGrupa` нарочно не знае кой е влязъл, затова дървото се
  // цеди веднъж тук и групата получава готови деца на всички нива. Правата
  // идват от /api/auth/permissions (решение 9); `skritoZa` маха записа за
  // хора с дадена политика — „Моят профил“ на администратора е в групата.
  const dostapni = (zapisi: NavItem[]): NavItem[] =>
    zapisi
      .filter((item) => hasPolicy(item.policy)
        && (item.skritoZa === undefined || !hasPolicy(item.skritoZa)))
      .map((item) => (item.children ? { ...item, children: dostapni(item.children) } : item));

  return (
    <div className="shell">
      <aside className={navOpen ? 'shell__nav shell__nav--open' : 'shell__nav'}>
        <span className="shell__logo">Перо.</span>

        <nav aria-label="Основна навигация">
          {dostapni(NAVIGATION).map((item) => {
            const deca = item.children ?? [];

            // Чекмеджето се затваря при избор на дете, но не и при клик върху
            // името на групата: иначе подменюто се скрива в мига, в който се
            // е отворило (Р171).
            if (deca.length > 0) {
              return (
                <MenyuGrupa
                  key={item.path}
                  group={item}
                  items={deca}
                  onSelect={() => setNavOpen(false)}
                />
              );
            }

            return (
              <NavLink
                key={item.path}
                to={item.path}
                end={item.path === '/'}
                className={({ isActive }) =>
                  isActive ? 'shell__link shell__link--active' : 'shell__link'
                }
                onClick={() => setNavOpen(false)}
              >
                <EtiketVMenyuto item={item} />
              </NavLink>
            );
          })}
        </nav>

        <a className="shell__vanshna" href="/hangfire" target="_blank" rel="noreferrer">
          Фонови задачи ↗
        </a>
      </aside>

      <div className="shell__main">
        <header className="shell__top">
          <button
            type="button"
            className="shell__burger"
            aria-label="Меню"
            aria-expanded={navOpen}
            onClick={() => setNavOpen((open) => !open)}
          >
            <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none"
              stroke="currentColor" strokeWidth={2} strokeLinecap="round">
              <path d="M4 7h16M4 12h16M4 17h16" />
            </svg>
          </button>

          <div className="shell__user">
            <span className="shell__email">{user?.email}</span>
            <span className="shell__role">{user?.roles.join(', ')}</span>
          </div>

          <Link className="shell__out" to="/profil">
            Профил
          </Link>

          <button type="button" className="shell__out" onClick={() => void logout()}>
            Изход
          </button>
        </header>

        <main className="shell__content" id="sadarzhanie">
          {/* Извън границата за зареждане: опашката не бива да зависи от това
              дали следващият екран още пътува (Р186). */}
          <KachvaneProvider>
            {/* Екраните се зареждат по заявка (виж App.tsx), затова тук трябва
                граница: без нея React хвърля при първото отваряне на екран,
                чийто набор още пътува. */}
            <Suspense
              fallback={
                // Без клас от страница: нейният стил пътува заедно с нея и при
                // първото показване още го няма.
                <p style={{ color: 'var(--ink2)', fontSize: 14 }}>Зарежда екрана…</p>
              }
            >
              <Outlet />
            </Suspense>
          </KachvaneProvider>
        </main>
      </div>

      {navOpen && <div className="shell__scrim" onClick={() => setNavOpen(false)} />}
    </div>
  );
}