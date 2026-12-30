import { useState, type FormEvent } from 'react';

import { useVhodat } from '../../auth/Vhodat';
import { Greshka, Pole, PoleParola, tekstNaGreshka } from './Forma';

interface VhodFormaProps {
  /** Вика се след успешен вход — страницата пренасочва, попъпът се затваря. */
  onUspeh: () => void;
}

/**
 * Формата за вход (решение 12) — една и съща в попъпа на хедъра и в лявата
 * част на /vhod. „Запомни ме“ решава дали бисквитката е постоянна, или
 * сесийна (решение 13); Google бутонът е нефункционален до истинската OAuth
 * задача — прецедентът е „Импортиране/Експортиране“ при Продукти.
 */
export function VhodForma({ onUspeh }: VhodFormaProps) {
  const { vlez } = useVhodat();

  const [identifikator, setIdentifikator] = useState('');
  const [parola, setParola] = useState('');
  const [zapomni, setZapomni] = useState(false);
  const [greshka, setGreshka] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setPrashta(true);

    try {
      await vlez(identifikator, parola, zapomni);
      onUspeh();
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <form onSubmit={izprati} noValidate>
      <Greshka tekst={greshka} />

      {/* autocomplete="username": браузърът попълва запазеното (решение 12). */}
      <Pole
        etiket="Потребителско име или имейл адрес"
        stoynost={identifikator}
        promeni={setIdentifikator}
        avtomatichno="username"
        zadalzhitelno
      />

      <PoleParola
        etiket="Парола"
        stoynost={parola}
        promeni={setParola}
        avtomatichno="current-password"
      />

      <label className="pf-otmetka">
        <input
          type="checkbox"
          checked={zapomni}
          onChange={(sabitie) => setZapomni(sabitie.target.checked)}
        />
        <span>Запомни ме</span>
      </label>

      <button type="submit" className="pf-glaven" disabled={prashta}>
        {prashta ? 'Влизане…' : 'Вход'}
      </button>

      <p className="pf-pod">
        <a href="/zabravena-parola">Забравена парола?</a>
      </p>

      <div className="pf-razdelitel" role="presentation">
        <span>или</span>
      </div>

      {/* Нефункционален нарочно: истинската Google автентикация е извън
          обхвата. aria-disabled, не disabled — причината стига и до човек
          с клавиатура. */}
      <button
        type="button"
        className="pf-google"
        aria-disabled="true"
        title="Предстои"
      >
        <GoogleZnak />
        Продължи с Google
      </button>
    </form>
  );
}

function GoogleZnak() {
  return (
    <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24">
      <path
        fill="#4285F4"
        d="M23.5 12.3c0-.9-.1-1.5-.3-2.2H12v4.1h6.5c-.1 1.1-.8 2.7-2.4 3.8l3.7 2.9c2.2-2 3.7-5 3.7-8.6z"
      />
      <path
        fill="#34A853"
        d="M12 24c3.2 0 5.9-1.1 7.9-2.9l-3.7-2.9c-1 .7-2.4 1.2-4.2 1.2-3.2 0-5.9-2.1-6.8-5L1.3 17.3C3.3 21.3 7.3 24 12 24z"
      />
      <path
        fill="#FBBC05"
        d="M5.2 14.4c-.2-.7-.4-1.5-.4-2.4s.1-1.7.4-2.4L1.3 6.7C.5 8.3 0 10.1 0 12s.5 3.7 1.3 5.3l3.9-2.9z"
      />
      <path
        fill="#EA4335"
        d="M12 4.6c1.8 0 3 .8 3.7 1.4l3.3-3.2C17.9 1 15.2 0 12 0 7.3 0 3.3 2.7 1.3 6.7l3.9 2.9c.9-2.9 3.6-5 6.8-5z"
      />
    </svg>
  );
}
