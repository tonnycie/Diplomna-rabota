import { createBrowserRouter, Navigate, RouterProvider } from 'react-router';

import { ProtectedRoute } from './auth/ProtectedRoute';
import { ROLES, useAuth } from './auth/AuthProvider';
import { AdminShell } from './components/AdminShell';
import { LoginPage } from './pages/LoginPage';
import { ZabravenaParolaPage } from './pages/ZabravenaParolaPage';
import { NovaParolaPage } from './pages/NovaParolaPage';
import { DobreDoshliPage } from './pages/DobreDoshliPage';
import { ProduktiPage } from './pages/ProduktiPage';
import { ProduktForm } from './pages/ProduktForm';
import { MediyaDetail } from './pages/MediyaDetail';
import { MediyaPage } from './pages/MediyaPage';
import { KategoriiPage } from './pages/KategoriiPage';
import { KategoriyaForm } from './pages/KategoriyaForm';
import { MarkiPage } from './pages/MarkiPage';
import { MarkaForm } from './pages/MarkaForm';
import { TagovePage } from './pages/TagovePage';
import { TagForm } from './pages/TagForm';
import { AtributiPage } from './pages/AtributiPage';
import { AtributForm } from './pages/AtributForm';
import { AtributniGrupiPage } from './pages/AtributniGrupiPage';
import { PotrebiteliPage } from './pages/PotrebiteliPage';
import { PotrebitelDetail } from './pages/PotrebitelDetail';
import { PotrebitelNov } from './pages/PotrebitelNov';
import { ProfilPage } from './pages/ProfilPage';
import { DnevnikPage } from './pages/DnevnikPage';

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

const REDAKTORI = [ROLES.administrator, ROLES.manager, ROLES.editor];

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

      {
        path: 'produkti',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <ProduktiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Стои ПРЕД produkti/:id, иначе „nov“ се чете като ид и екранът иска
        // от сървъра продукт с име „nov“.
        //
        // Без редактора: създаването е под политика „каталог“. Форма, чийто
        // бутон „Запази“ винаги връща 403, е по-лоша от липсваща форма.
        path: 'produkti/nov',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <ProduktForm />
          </ProtectedRoute>
        ),
      },
      {
        // Трите роли: четенето е под „служител“, защото блог статия сочи към
        // продукт. Самата форма заключва полетата за редактора.
        path: 'produkti/:id',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <ProduktForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'kategorii',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <KategoriiPage />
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
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <KategoriyaForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'kategorii/:id',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <KategoriyaForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'marki',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <MarkiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Пред marki/:id, иначе „nova“ се чете като ид.
        path: 'marki/nova',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <MarkaForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'marki/:id',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <MarkaForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'tagove',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <TagovePage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'tagove/nov',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <TagForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'tagove/:id',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <TagForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'atributi',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <AtributiPage />
          </ProtectedRoute>
        ),
      },
      {
        // Пред atributi/:id, иначе „nov“ се чете като ид.
        path: 'atributi/nov',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <AtributForm />
          </ProtectedRoute>
        ),
      },
      {
        // Също пред atributi/:id — „grupi“ не е ид.
        path: 'atributi/grupi',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <AtributniGrupiPage />
          </ProtectedRoute>
        ),
      },
      {
        path: 'atributi/:id',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <AtributForm />
          </ProtectedRoute>
        ),
      },

      {
        path: 'mediya',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager, ROLES.editor]}>
            <MediyaPage />
          </ProtectedRoute>
        ),
      },

      {
        path: 'mediya/:id',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager, ROLES.editor]}>
            <MediyaDetail />
          </ProtectedRoute>
        ),
      },

      {
        path: 'porachki',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <Placeholder title="Поръчки" />
          </ProtectedRoute>
        ),
      },
      {
        path: 'klienti',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.manager]}>
            <Placeholder title="Клиенти" />
          </ProtectedRoute>
        ),
      },
      {
        path: 'sadarzhanie',
        element: (
          <ProtectedRoute roles={[ROLES.administrator, ROLES.editor]}>
            <Placeholder title="Съдържание" />
          </ProtectedRoute>
        ),
      },
      {
        path: 'potrebiteli',
        element: (
          <ProtectedRoute roles={[ROLES.administrator]}>
            <PotrebiteliPage />
          </ProtectedRoute>
        ),
      },
      {
        // Стои ПРЕДИ potrebiteli/:id, иначе „nov“ се чете като ид на профил
        // и екранът иска от сървъра потребител с име „nov“.
        path: 'potrebiteli/nov',
        element: (
          <ProtectedRoute roles={[ROLES.administrator]}>
            <PotrebitelNov />
          </ProtectedRoute>
        ),
      },
      {
        path: 'potrebiteli/:id',
        element: (
          <ProtectedRoute roles={[ROLES.administrator]}>
            <PotrebitelDetail />
          </ProtectedRoute>
        ),
      },

      {
        path: 'dnevnik',
        element: (
          <ProtectedRoute roles={[ROLES.administrator]}>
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
          <ProtectedRoute roles={[ROLES.administrator]}>
            <Placeholder title="Настройки" />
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