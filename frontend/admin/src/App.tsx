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
import { ProduktDetail } from './pages/ProduktDetail';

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
        path: 'produkti/nov',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <ProduktForm />
          </ProtectedRoute>
        ),
      },
      {
        path: 'produkti/:id',
        element: (
          <ProtectedRoute roles={REDAKTORI}>
            <ProduktDetail />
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