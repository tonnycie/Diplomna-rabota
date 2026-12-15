import { useAdres } from './adres';
import { Footer } from './components/footer/Footer';
import { Header } from './components/header/Header';
import { KatalogPage } from './pages/KatalogPage';
import { NachalnaPage } from './pages/NachalnaPage';

/**
 * Изгледът се избира по адреса, без библиотека за маршрути (решение Р73).
 *
 * Всеки от тези адреси се рендира и от сървъра (Р1): ASP.NET връща готовия
 * HTML, React го поема. Тоест маршрутизирането вече е направено веднъж — тук
 * остава само изборът кой компонент да поеме вече определената страница.
 *
 * Адресите, които още нямат изглед (продукт, марка, серия, тагове, блог),
 * остават на сървърното рендиране: Етап 8 рисува продуктовата страница,
 * Етап 15 — блога. Дотогава React не ги пипа и те изглеждат както сървърът
 * ги е върнал.
 */
export function App() {
  const adres = useAdres();

  if (adres.path === '/') {
    return (
      <>
        <Skip />
        <Header />
        <NachalnaPage />
        <Footer />
      </>
    );
  }

  if (adres.path.startsWith('/kategoriya/') || adres.path === '/tarsene') {
    return (
      <>
        <Skip />
        <Header />
        <KatalogPage adres={adres} />
        <Footer />
      </>
    );
  }

  return (
    <>
      <Skip />
      <Header />
      <main className="wrap" id="sadarzhanie">
        <p>Тази страница се рисува от сървъра. Съдържанието ѝ идва в следващ етап.</p>
      </main>
      <Footer />
    </>
  );
}

function Skip() {
  return (
    <a className="skip-link" href="#sadarzhanie">
      Към съдържанието
    </a>
  );
}
