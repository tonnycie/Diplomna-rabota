import { useAdres } from './adres';
import { Footer } from './components/footer/Footer';
import { Header } from './components/header/Header';
import { KatalogPage } from './pages/KatalogPage';
import { NachalnaPage } from './pages/NachalnaPage';
import { ProduktPage } from './pages/ProduktPage';

/**
 * Изгледът се избира по адреса, без библиотека за маршрути (решение Р73).
 *
 * Всеки от тези адреси се рендира и от сървъра (Р1): ASP.NET връща готовия
 * HTML, React го поема. Тоест маршрутизирането вече е направено веднъж — тук
 * остава само изборът кой компонент да поеме вече определената страница.
 *
 * Адресите, които още нямат изглед (блог), остават на сървърното рендиране:
 * Етап 15 рисува блога. Дотогава React не ги пипа и те изглеждат както
 * сървърът ги е върнал.
 *
 * Марката, серията и тагът минават през `KatalogPage` (Р83): те са същият
 * списък с друга основа, значи и същият изглед. Отделен компонент за тях би
 * бил трети препис на решетката.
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

  if (adres.path.startsWith('/produkt/')) {
    return (
      <>
        <Skip />
        <Header />
        <ProduktPage adres={adres} />
        <Footer />
      </>
    );
  }

  if (
    adres.path.startsWith('/kategoriya/') ||
    adres.path.startsWith('/marka/') ||
    adres.path.startsWith('/podaraci/') ||
    adres.path === '/tarsene'
  ) {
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
