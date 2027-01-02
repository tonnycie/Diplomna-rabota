import { lazy } from 'react';
import { createBrowserRouter, Navigate, RouterProvider } from 'react-router';

import { ProtectedRoute } from './auth/ProtectedRoute';
import { POLICIES, useAuth } from './auth/AuthProvider';
import { AdminShell } from './components/AdminShell';
import { LoginPage } from './pages/LoginPage';
import { ZabravenaParolaPage } from './pages/ZabravenaParolaPage';
import { NovaParolaPage } from './pages/NovaParolaPage';
import { DobreDoshliPage } from './pages/DobreDoshliPage';

/*
 * Екраните се зареждат по заявка. Наборът на панела мина 500 kB още в Етап
 * 4 и всеки нов екран го расте — а човек, който отваря „Продукти“, не чака
 * кода на дневника, на медията и на страницата на продукта.
 *
 * Входът, обвивката и четирите публични екрана остават в основния набор:
 * те се отварят първи и разделянето им само би добавило едно чакане.
 */
const ProduktiPage = lazy(() =>
  import('./pages/ProduktiPage').then((modul) => ({ default: modul.ProduktiPage })),
);
const EksportiPage = lazy(() =>
  import('./pages/EksportiPage').then((modul) => ({ default: modul.EksportiPage })),
);
const ProduktRedaktirane = lazy(() =>
  import('./pages/ProduktRedaktirane').then((modul) => ({ default: modul.ProduktRedaktirane })),
);
const DobaviSnimkaPage = lazy(() =>
  import('./pages/DobaviSnimkaPage').then((modul) => ({ default: modul.DobaviSnimkaPage })),
);
const MediyaDetail = lazy(() =>
  import('./pages/MediyaDetail').then((modul) => ({ default: modul.MediyaDetail })),
);
const MediyaPage = lazy(() =>
  import('./pages/MediyaPage').then((modul) => ({ default: modul.MediyaPage })),
);
const KategoriiPage = lazy(() =>
  import('./pages/KategoriiPage').then((modul) => ({ default: modul.KategoriiPage })),
);
const KategoriiPodredba = lazy(() =>
  import('./pages/KategoriiPodredba').then((modul) => ({ default: modul.KategoriiPodredba })),
);
const KategoriyaForm = lazy(() =>
  import('./pages/KategoriyaForm').then((modul) => ({ default: modul.KategoriyaForm })),
);
const MarkiPage = lazy(() =>
  import('./pages/MarkiPage').then((modul) => ({ default: modul.MarkiPage })),
);
const MarkaForm = lazy(() =>
  import('./pages/MarkaForm').then((modul) => ({ default: modul.MarkaForm })),
);
const TagovePage = lazy(() =>
  import('./pages/TagovePage').then((modul) => ({ default: modul.TagovePage })),
);
const TagForm = lazy(() =>
  import('./pages/TagForm').then((modul) => ({ default: modul.TagForm })),
);
const AtributiPage = lazy(() =>
  import('./pages/AtributiPage').then((modul) => ({ default: modul.AtributiPage })),
);
const AtributForm = lazy(() =>
  import('./pages/AtributForm').then((modul) => ({ default: modul.AtributForm })),
);
const AtributniGrupiPage = lazy(() =>
  import('./pages/AtributniGrupiPage').then((modul) => ({ default: modul.AtributniGrupiPage })),
);
const AtributTerminiPage = lazy(() =>
  import('./pages/AtributTerminiPage').then((modul) => ({ default: modul.AtributTerminiPage })),
);
const PotrebiteliPage = lazy(() =>
  import('./pages/PotrebiteliPage').then((modul) => ({ default: modul.PotrebiteliPage })),
);
const PotrebitelDetail = lazy(() =>
  import('./pages/PotrebitelDetail').then((modul) => ({ default: modul.PotrebitelDetail })),
);
const PotrebitelNov = lazy(() =>
  import('./pages/PotrebitelNov').then((modul) => ({ default: modul.PotrebitelNov })),
);
const RoliPage = lazy(() =>
  import('./pages/RoliPage').then((modul) => ({ default: modul.RoliPage })),
);
const ProfilPage = lazy(() =>
  import('./pages/ProfilPage').then((modul) => ({ default: modul.ProfilPage })),
);
const DnevnikPage = lazy(() =>
  import('./pages/DnevnikPage').then((modul) => ({ default: modul.DnevnikPage })),
);
const NastroykiPage = lazy(() =>
  import('./pages/NastroykiPage').then((modul) => ({ default: modul.NastroykiPage })),
);
const MagazinNastroykiPage = lazy(() =>
  import('./pages/MagazinNastroykiPage').then((modul) => ({
    default: modul.MagazinNastroykiPage,
  })),
);
const ChestoKupuvaniPage = lazy(() =>
  import('./pages/ChestoKupuvaniPage').then((modul) => ({ default: modul.ChestoKupuvaniPage })),
);
const ChestoKupuvaniForm = lazy(() =>
  import('./pages/ChestoKupuvaniForm').then((modul) => ({ default: modul.ChestoKupuvaniForm })),
);
const KuponiPage = lazy(() =>
  import('./pages/KuponiPage').then((modul) => ({ default: modul.KuponiPage })),
);
const PorachkiPage = lazy(() =>
  import('./pages/PorachkiPage').then((modul) => ({ default: modul.PorachkiPage })),
);
const PorachkaDetail = lazy(() =>
  import('./pages/PorachkaDetail').then((modul) => ({ default: modul.PorachkaDetail })),
);
const SkladPage = lazy(() =>
  import('./pages/SkladPage').then((modul) => ({ default: modul.SkladPage })),
);
const DanatsiPage = lazy(() =>
  import('./pages/DanatsiPage').then((modul) => ({
    default: modul.DanatsiPage,
  })),
);
const DostavkaNastroykiPage = lazy(() =>
  import('./pages/DostavkaNastroykiPage').then((modul) => ({
    default: modul.DostavkaNastroykiPage,
  })),
);
const SeoNastroykiPage = lazy(() =>
  import('./pages/SeoNastroykiPage').then((modul) => ({ default: modul.SeoNastroykiPage })),
);
const PrenasochvaniyaPage = lazy(() =>
  import('./pages/PrenasochvaniyaPage').then((modul) => ({ default: modul.PrenasochvaniyaPage })),
);
const MarketingImeyliPage = lazy(() =>
  import('./pages/MarketingImeyliPage').then((modul) => ({ default: modul.MarketingImeyliPage })),
);
const AnaliziProduktiPage = lazy(() =>
  import('./pages/AnaliziProduktiPage').then((modul) => ({ default: modul.AnaliziProduktiPage })),
);
const AnaliziPrihodiPage = lazy(() =>
  import('./pages/AnaliziPrihodiPage').then((modul) => ({ default: modul.AnaliziPrihodiPage })),
);
const AnaliziPechalbaPage = lazy(() =>
  import('./pages/AnaliziPechalbaPage').then((modul) => ({ default: modul.AnaliziPechalbaPage })),
);
const AnaliziPorachkiPage = lazy(() =>
  import('./pages/AnaliziPorachkiPage').then((modul) => ({ default: modul.AnaliziPorachkiPage })),
);
const AnaliziVariaciiPage = lazy(() =>
  import('./pages/AnaliziVariaciiPage').then((modul) => ({ default: modul.AnaliziVariaciiPage })),
);
const AnaliziKategoriiPage = lazy(() =>
  import('./pages/AnaliziKategoriiPage').then((modul) => ({ default: modul.AnaliziKategoriiPage })),
);
const AnaliziKodovePage = lazy(() =>
  import('./pages/AnaliziKodovePage').then((modul) => ({ default: modul.AnaliziKodovePage })),
);
const BlogPublikaciiPage = lazy(() =>
  import('./pages/BlogPublikaciiPage').then((modul) => ({ default: modul.BlogPublikaciiPage })),
);
const BlogPublikaciya = lazy(() =>
  import('./pages/BlogPublikaciya').then((modul) => ({ default: modul.BlogPublikaciya })),
);
const BlogKategoriiPage = lazy(() =>
  import('./pages/BlogTerminiPage').then((modul) => ({ default: modul.BlogKategoriiPage })),
);
const BlogKomentariPage = lazy(() =>
  import('./pages/BlogKomentariPage').then((modul) => ({ default: modul.BlogKomentariPage })),
);
const BlogEtiketiPage = lazy(() =>
  import('./pages/BlogTerminiPage').then((modul) => ({ default: modul.BlogEtiketiPage })),
);

/** Временни страници — пълнят се в следващите етапи. */
function Placeholder({ title }: { title: string }) {
  return (
    <>
      <h1 style={{ fontSize: 26, marginBottom: 8 }}>{title}</h1>
      <p style={{ color: 'var(--ink2)', fontSize: 14 }}>
        Екранът се пълни в следващите етапи.
      </p>
    </>
  );
}

/* Анонимните също имат маршрути. Връзката от писмо за нова парола или за
   покана носи имейл и токен в адреса и трябва да отвори своя екран. Докато
   App връщаше направо <LoginPage /> за всеки адрес без сесия, човекът от
   писмото виждаше формата за вход, а токенът оставаше неизползван в адресната
   лента — и връзката изтичаше, без да е сгрешил нищо. */
const publichenRouter = createBrowserRouter([
  { path: '/zabravena-parola', element: <ZabravenaParolaPage /> },
  { path: '/nova-parola', element: <NovaParolaPage /> },
  { path: '/dobre-doshli', element: <DobreDoshliPage /> },

  // Всичко останало без сесия е входът — както беше и преди.
  { path: '*', element: <LoginPage /> },
]);

/* Data router вместо <BrowserRouter>. Нужен е, защото useBlocker —
   предупреждението при незаписани промени — работи само с него. */
const router = createBrowserRouter([
  {
    element: <AdminShell />,
    children: [
      { index: true, element: <Placeholder title="Табло" /> },

      // Блогът (задача „Блог“, Етап 4). Всичко е под „съдържание“ (решение 2).
      // Четирите постоянни адреса стоят ПРЕДИ publikacii/:id, иначе „nova“ и
      // „kategorii“ се четат като ид на публикация.
      {
        path: 'publikacii',
        element: (
          <ProtectedRoute policy={POLICIES.content}>
            <BlogPublikaciiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Ключът: този маршрут и publikacii/:id рисуват един компонент на едно
        // място (Р171) — различният ключ започва страницата наново.
        path: 'publikacii/nova',
        element: (
          <ProtectedRoute policy={POLICIES.content}>
            <BlogPublikaciya key="nova" isNew />
          </ProtectedRoute>
        ),
      },
      {
        path: 'publikacii/kategorii',
        element: (
          <ProtectedRoute policy={POLICIES.content}>
            <BlogKategoriiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'publikacii/etiketi',
        element: (
          <ProtectedRoute policy={POLICIES.content}>
            <BlogEtiketiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'publikacii/komentari',
        element: (
          <ProtectedRoute policy={POLICIES.content}>
            <BlogKomentariPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'publikacii/:id',
        element: (
          <ProtectedRoute policy={POLICIES.content}>
            <BlogPublikaciya />
          </ProtectedRoute>
        ),
      },

      {
        path: 'produkti',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <ProduktiPage />
          </ProtectedRoute>
        ),
      },
      // Трите маршрута на продукта рисуват новата страница. В нея работят
      // заглавието и двете описания (Р199), а другите секции са само вид (Р194).
      // Старата форма чака без маршрут в `pages/ProduktForm.tsx`: функциите се
      // вземат оттам, една по една.
      {
        // Стои ПРЕД produkti/:id, иначе „nov“ се чете като ид на продукт.
        //
        // Без редактора: създаването е под политика „каталог“. Страница, чийто
        // запис винаги връща 403, е по-лоша от липсваща страница.
        //
        // Ключът е заради менюто (Р171). Този маршрут и produkti/:id рисуват
        // един и същ компонент на едно и също място, затова React би пазил
        // състоянието му. Различният ключ започва страницата наново.
        path: 'produkti/nov',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <ProduktRedaktirane key="nov" isNew />
          </ProtectedRoute>
        ),
      },
      {
        // „Дублиране“ (Р180). Засега е същата празна страница: попълването от
        // другия продукт чака в старата форма (Р194). Ид-то е в пътя, не в
        // `?…`: пазачът за незаписани промени сравнява само пътя и „Добави нов
        // продукт“ от менюто би изтрило написаното без въпрос.
        path: 'produkti/nov/kopie/:originalId',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <ProduktRedaktirane key="kopie" isNew />
          </ProtectedRoute>
        ),
      },
      {
        // Трите роли: четенето е под „служител“, защото блог статия сочи към
        // продукт. Записът е под „каталог“ и редакторът няма право на него.
        path: 'produkti/:id',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <ProduktRedaktirane />
          </ProtectedRoute>
        ),
      },

      {
        path: 'kategorii',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <KategoriiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Старото дърво, сега изглед „Подредба“. Стои ПРЕД kategorii/:id,
        // иначе „podredba“ се чете като ид на категория. Трите роли като
        // таблицата: редакторът гледа структурата, бутоните за писане ги
        // няма за него.
        path: 'kategorii/podredba',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <KategoriiPodredba />
          </ProtectedRoute>
        ),
      },
      {
        // Стои ПРЕД kategorii/:id, иначе „nova“ се чете като ид и екранът
        // иска от сървъра категория с име „nova“.
        //
        // Без редактора: четенето на дървото е под политика „медия“, а
        // писането под „каталог“. Форма, чийто бутон „Запази“ винаги връща
        // 403, е по-лоша от липсваща форма.
        path: 'kategorii/nova',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <KategoriyaForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'kategorii/:id',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <KategoriyaForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'marki',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <MarkiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Пред marki/:id, иначе „nova“ се чете като ид.
        path: 'marki/nova',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <MarkaForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'marki/:id',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <MarkaForm />
          </ProtectedRoute>
        ),
      },

      // Общият изглед „Експорти“ (задача „Експорт/импорт“, решение 14):
      // фидовете и импортите с техните статуси. Без редактора — всичко по
      // експорта е под политика „каталог“.
      {
        path: 'eksporti',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <EksportiPage />
          </ProtectedRoute>
        ),
      },

      // „Често купувани заедно“ (Р218). И трите без редактора, както е и в
      // менюто: четенето на бъндълите е под „служител“, но екранът е за
      // писане, а записът е под „каталог“.
      {
        path: 'chesto-kupuvani',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <ChestoKupuvaniPage />
          </ProtectedRoute>
        ),
      },
      {
        // Стои ПРЕД chesto-kupuvani/:id, иначе „nov“ се чете като ид.
        path: 'chesto-kupuvani/nov',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <ChestoKupuvaniForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'chesto-kupuvani/:id',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <ChestoKupuvaniForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'tagove',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <TagovePage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'tagove/nov',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <TagForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'tagove/:id',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <TagForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'atributi',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <AtributiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Пред atributi/:id, иначе „nov“ се чете като ид.
        path: 'atributi/nov',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <AtributForm />
          </ProtectedRoute>
        ),
      },
      {
        // Също пред atributi/:id — „grupi“ не е ид.
        path: 'atributi/grupi',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <AtributniGrupiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Пред atributi/:id по реда на останалите; сблъсък с „nov“ и „grupi“
        // няма — те нямат опашка „/termini“. Трите роли като таблицата:
        // редакторът гледа термините, бутоните за писане ги няма за него.
        path: 'atributi/:id/termini',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <AtributTerminiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'atributi/:id',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <AtributForm />
          </ProtectedRoute>
        ),
      },

      {
        // Истинският екран е в Етап 16. Маршрутът е тук, защото записът вече е
        // в менюто, а непознат адрес пренасочва към таблото (Р171).
        path: 'otzivi',
        element: (
          <ProtectedRoute policy={POLICIES.catalog}>
            <Placeholder title="Отзиви" />
          </ProtectedRoute>
        ),
      },

      {
        path: 'mediya',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <MediyaPage />
          </ProtectedRoute>
        ),
      },

      {
        // Стои ПРЕД mediya/:id, иначе „dobavi“ се чете като ид на файл.
        path: 'mediya/dobavi',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <DobaviSnimkaPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'mediya/:id',
        element: (
          <ProtectedRoute policy={POLICIES.staff}>
            <MediyaDetail />
          </ProtectedRoute>
        ),
      },

      {
        path: 'porachki',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <PorachkiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'porachki/:id',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <PorachkaDetail />
          </ProtectedRoute>
        ),
      },
      {
        path: 'sklad',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <SkladPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'kuponi',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <KuponiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Писмата на магазина (решение 11). Ролите са като на съседите:
        // администратор + управител — редакторът не вижда поръчките, значи и
        // писмата им.
        path: 'marketing/imeyli',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <MarketingImeyliPage />
          </ProtectedRoute>
        ),
      },
      // „Анализи“ (Р254): шест страници със съдържание, „Наличност“ е
      // заглушка. Самата група води към „Продукти“.
      { path: 'analizi', element: <Navigate to="/analizi/produkti" replace /> },
      {
        path: 'analizi/produkti',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziProduktiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/prihodi',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziPrihodiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/pechalba',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziPechalbaPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/porachki',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziPorachkiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/variacii',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziVariaciiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/kategorii',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziKategoriiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/kodove',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <AnaliziKodovePage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'analizi/nalichnost',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <Placeholder title="Анализи → Наличност" />
          </ProtectedRoute>
        ),
      },
      {
        path: 'klienti',
        element: (
          <ProtectedRoute policy={POLICIES.orders}>
            <Placeholder title="Клиенти" />
          </ProtectedRoute>
        ),
      },
      {
        path: 'potrebiteli',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <PotrebiteliPage />
          </ProtectedRoute>
        ),
      },
      {
        // Стои ПРЕДИ potrebiteli/:id, иначе „nov“ се чете като ид на профил
        // и екранът иска от сървъра потребител с име „nov“.
        path: 'potrebiteli/nov',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <PotrebitelNov />
          </ProtectedRoute>
        ),
      },
      {
        // Също ПРЕД potrebiteli/:id — „roli“ не е ид (решение 1).
        path: 'potrebiteli/roli',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <RoliPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'potrebiteli/:id',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <PotrebitelDetail />
          </ProtectedRoute>
        ),
      },

      {
        path: 'dnevnik',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <DnevnikPage />
          </ProtectedRoute>
        ),
      },

      // Профилът е за всеки влязъл: това е собствената парола, не чужд
      // достъп. Затова е без ProtectedRoute — AdminShell вече е зад сесия.
      { path: 'profil', element: <ProfilPage /> },

      {
        path: 'nastroyki',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <NastroykiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'nastroyki/seo',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <SeoNastroykiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'nastroyki/magazin',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <MagazinNastroykiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'nastroyki/dostavka',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <DostavkaNastroykiPage />
          </ProtectedRoute>
        ),
      },
      {
        // „Данъци“ (Р321–Р324): ставката на ДДС пипа всяка нова поръчка.
        path: 'nastroyki/danatsi',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <DanatsiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Сървърът пуска и управителя да пише пренасочвания — смяната на
        // адрес е негова работа. Екранът обаче живее сред настройките, а
        // те са за администратора (решението е в `navigation.ts`). Докато
        // управителят не вижда настройките, той няма и откъде да отвори този
        // екран; връзка от продуктовия екран влиза с Етап 8.
        path: 'nastroyki/prenasochvaniya',
        element: (
          <ProtectedRoute policy={POLICIES.admin}>
            <PrenasochvaniyaPage />
          </ProtectedRoute>
        ),
      },

      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
]);

export function App() {
  const { status } = useAuth();

  if (status === 'checking') {
    return (
      <main className="wrap" style={{ padding: '64px var(--gutter)' }}>
        <p style={{ color: 'var(--ink2)' }}>Проверка на сесията…</p>
      </main>
    );
  }

  if (status === 'anonymous') {
    return <RouterProvider router={publichenRouter} />;
  }

  return <RouterProvider router={router} />;
}