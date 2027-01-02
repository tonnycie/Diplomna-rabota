import { useAdres } from './adres';
import { PazenaZona } from './auth/PazenaZona';
import { VhodatProvider } from './auth/Vhodat';
import { Footer } from './components/footer/Footer';
import { Header } from './components/header/Header';
import { FooterZaPorachka, HeaderZaPorachka } from './components/porachka/HeaderZaPorachka';
import { KolichkataProvider } from './kolichka/Kolichkata';
import { BlogPage } from './pages/BlogPage';
import { GotovoPage } from './pages/GotovoPage';
import { KatalogPage } from './pages/KatalogPage';
import { KolichkaPage } from './pages/KolichkaPage';
import { NachalnaPage } from './pages/NachalnaPage';
import { PorachkaPage } from './pages/PorachkaPage';
import { NovaParolaPage } from './pages/NovaParolaPage';
import { PotvardiImeylPage } from './pages/PotvardiImeylPage';
import { ProduktPage } from './pages/ProduktPage';
import { ProfilPage } from './pages/ProfilPage';
import { RegistraciyaPage } from './pages/RegistraciyaPage';
import { StatiyaPage } from './pages/StatiyaPage';
import { VhodPage } from './pages/VhodPage';
import { ZabravenaParolaPage } from './pages/ZabravenaParolaPage';

/**
 * Изгледът се избира по адреса, без библиотека за маршрути (решение Р73).
 *
 * Етап 9 потвърди решението, вместо да го отмени. Планът предлагаше router
 * заради профила (Р89), но витрината навигира с обикновени `<a href>` и всеки
 * неин адрес се рендира от сървъра — тоест маршрутизирането вече е направено
 * веднъж, и то така, че да работи без JavaScript. Router тук би бил ВТОРИ
 * източник на истината за адреса, а вложената рамка на профила е компонент, не
 * маршрут. Остана само пазената зона — един `if`.
 *
 * Блогът (`/blog` и `/blog/{slug}`, задача „Блог“) вече има изглед и тук: React
 * чете същите данни, от които сървърът рисува страницата без JavaScript (Р67).
 * Адрес, който никой изглед не познава, остава на сървърното рендиране.
 *
 * Марката, серията и тагът минават през `KatalogPage` (Р83): те са същият
 * списък с друга основа, значи и същият изглед.
 */
export function App() {
  // Количката е ВЪТРЕ във входа: при вход количката на госта се слива в
  // профилната на сървъра (Р95), значи контекстът на количката трябва да
  // може да чуе смяната на състоянието и да прочете наново.
  return (
    <VhodatProvider>
      <KolichkataProvider>
        <Stranicata />
      </KolichkataProvider>
    </VhodatProvider>
  );
}

function Stranicata() {
  const adres = useAdres();

  // Функция, която връща JSX, а НЕ вложен компонент: компонент, дефиниран в
  // тялото на друг, е нов тип при всяко рендиране, и React размонтира цялото
  // му поддърво. Тук това би значело изпразнена форма при всяко натискане на
  // клавиш в полето за имейл.

  // Стъпките на плащането носят СВОЙ хедър и футър (Р138): затворени, с един
  // изход. Пълният хедър там е 122 връзки встрани от екрана, на който човекът
  // трябва да остане — но напълно гол хедър е другата грешка, защото без
  // телефон и знак за сигурност доверието пада точно при въвеждането на данни.
  const plashtane = adres.path === '/poracha' || adres.path.startsWith('/porachka/');

  if (plashtane) {
    return (
      <>
        <Skip />
        <HeaderZaPorachka
          adres={adres}
          stapka={adres.path === '/poracha' ? 'dostavka' : 'gotovo'}
        />
        {sadarzhanie()}
        <FooterZaPorachka />
      </>
    );
  }

  return (
    <>
      <Skip />
      <Header adres={adres} />
      {sadarzhanie()}
      <Footer />
    </>
  );

  function sadarzhanie() {
    if (adres.path === '/') {
      return <NachalnaPage />;
    }

    if (adres.path.startsWith('/produkt/')) {
      return <ProduktPage adres={adres} />;
    }

    if (
      adres.path.startsWith('/kategoriya/') ||
      adres.path.startsWith('/marka/') ||
      adres.path.startsWith('/podaraci/') ||
      adres.path === '/tarsene'
    ) {
      return <KatalogPage adres={adres} />;
    }

    if (adres.path === '/blog' || adres.path === '/blog/') {
      return <BlogPage adres={adres} />;
    }

    if (adres.path.startsWith('/blog/')) {
      return <StatiyaPage adres={adres} />;
    }

    if (adres.path === '/kolichka') {
      return <KolichkaPage adres={adres} />;
    }

    if (adres.path === '/poracha') {
      return <PorachkaPage adres={adres} />;
    }

    if (adres.path.startsWith('/porachka/')) {
      return <GotovoPage adres={adres} />;
    }

    if (adres.path === '/vhod') {
      return <VhodPage adres={adres} />;
    }

    if (adres.path === '/registraciya') {
      return <RegistraciyaPage adres={adres} />;
    }

    if (adres.path === '/zabravena-parola') {
      return <ZabravenaParolaPage adres={adres} />;
    }

    if (adres.path === '/nova-parola') {
      return <NovaParolaPage adres={adres} />;
    }

    if (adres.path === '/potvardi-imeyl') {
      return <PotvardiImeylPage adres={adres} />;
    }

    if (adres.path === '/profil' || adres.path.startsWith('/profil/')) {
      return (
        <PazenaZona adres={adres}>
          <ProfilPage adres={adres} />
        </PazenaZona>
      );
    }

    return (
      <main className="wrap" id="sadarzhanie">
        <p>Тази страница се рисува от сървъра. Съдържанието ѝ идва в следващ етап.</p>
      </main>
    );
  }
}

function Skip() {
  return (
    <a className="skip-link" href="#sadarzhanie">
      Към съдържанието
    </a>
  );
}
