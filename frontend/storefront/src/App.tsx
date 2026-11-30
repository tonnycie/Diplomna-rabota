import { useSiteSettings } from './api/settings';
import { Footer } from './components/footer/Footer';
import { Header } from './components/header/Header';

export function App() {
  const { data, isPending, error } = useSiteSettings();

  return (
    <>
      <a className="skip-link" href="#sadarzhanie">
        Към съдържанието
      </a>

      <Header />

      <main className="proverka wrap" id="sadarzhanie">
        <h1 className="proverka__title">{data?.name ?? 'Перо'}</h1>
        <p className="proverka__lead">{data?.tagline}</p>

        {isPending && <p className="proverka__state">Зарежда настройките…</p>}

        {error && (
          <p className="proverka__error">
            Няма връзка с API-то. Проверѝ дали работи на https://localhost:7114.
          </p>
        )}

        {data && (
          <dl className="proverka__list">
            <dt>Имейл</dt>
            <dd>{data.email}</dd>
            <dt>Телефон</dt>
            <dd>{data.phone}</dd>
            <dt>Адрес</dt>
            <dd>{data.address}</dd>
            <dt>Работно време</dt>
            <dd>{data.workingHours}</dd>
          </dl>
        )}
      </main>

      <Footer />
    </>
  );
}