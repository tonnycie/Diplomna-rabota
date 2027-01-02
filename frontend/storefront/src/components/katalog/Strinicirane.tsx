import { SpisakNaStranici } from './SpisakNaStranici';

interface StriniciraneProps {
  stranica: number;
  stranici: number;
  pokazani: number;
  obshto: number;
  adresNaStranica: (nomer: number) => string;
  onZarediOshte: () => void;
  zarezhda: boolean;
}

/**
 * Страницирането (решение Р62, О30 и О40).
 *
 * И двете: бутон „Зареди още“ добавя следващите, а под него стои ИСТИНСКА
 * връзка `?page=n`. Връзката не е украса — тя е единственият път за робота,
 * за споделянето и за посетителя без JavaScript. Бутон, който сменя списъка
 * само в паметта, прави страница 2 недостижима.
 */
export function Strinicirane({
  stranica,
  stranici,
  pokazani,
  obshto,
  adresNaStranica,
  onZarediOshte,
  zarezhda,
}: StriniciraneProps) {
  if (obshto === 0) {
    return null;
  }

  const imaOshte = pokazani < obshto;

  return (
    <nav className="strinicirane" aria-label="Страници с резултати">
      <p className="strinicirane__broy">
        Показани <strong>{pokazani}</strong> от <strong>{obshto}</strong> продукта
      </p>

      {imaOshte && (
        <button
          type="button"
          className="strinicirane__oshte"
          onClick={onZarediOshte}
          disabled={zarezhda}
        >
          {zarezhda ? 'Зарежда…' : 'Зареди още'}
        </button>
      )}

      {stranici > 1 && (
        <SpisakNaStranici
          className="strinicirane__stranici"
          stranica={stranica}
          stranici={stranici}
          adresNaStranica={adresNaStranica}
        />
      )}
    </nav>
  );
}
