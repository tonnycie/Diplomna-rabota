import { NodeViewWrapper } from '@tiptap/react';
import type { NodeViewProps } from '@tiptap/react';
import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { vzemiKartichki } from '../../api/blog';
import { klasoveNaSnimka } from './statiya';
import type { BlokoveStorage, SnimkaVGaleriyata } from './statiya';
import { imeNaSayta } from './videoAdres';

/*
 * Как изглеждат блоковете на статията в редактора. Записът е в `renderHTML` на
 * всеки възел (`statiya.ts`); тук е само видът и полетата за надпис. Чуждите
 * сайтове не се питат: видеото е тъмна плочка с името на сайта.
 */

function blokove(editor: NodeViewProps['editor']): BlokoveStorage {
  return (editor.storage as unknown as { blokove: BlokoveStorage }).blokove;
}

function pozitsiya(getPos: NodeViewProps['getPos']): number | null {
  const pos = typeof getPos === 'function' ? getPos() : undefined;

  return typeof pos === 'number' ? pos : null;
}

/** Надписът под снимка и видео: по избор, чист текст. */
function PoleZaNadpis({ node, updateAttributes, editor }: NodeViewProps) {
  return (
    <input
      className="blok-nadpis"
      type="text"
      maxLength={300}
      placeholder="Надпис (по избор)"
      aria-label="Надпис (по избор)"
      value={String(node.attrs['nadpis'] ?? '')}
      readOnly={!editor.isEditable}
      onChange={(event) => updateAttributes({ nadpis: event.target.value })}
    />
  );
}

export function SnimkaIzgled(props: NodeViewProps) {
  const { node, selected } = props;
  // Размерът и мястото се виждат и тук (4.3): същите класове като в магазина.
  const klas = klasoveNaSnimka(String(node.attrs['shirina'] ?? ''), String(node.attrs['myasto'] ?? ''));

  return (
    <NodeViewWrapper as="figure" className={selected ? `${klas} blok blok--izbran` : `${klas} blok`}>
      <img src={String(node.attrs['src'] ?? '')} alt={String(node.attrs['alt'] ?? '')} draggable={false} />
      <PoleZaNadpis {...props} />
    </NodeViewWrapper>
  );
}

export function VideoIzgled(props: NodeViewProps) {
  const { node, selected } = props;
  const video = String(node.attrs['video'] ?? '');

  return (
    <NodeViewWrapper as="figure" className={selected ? 'video blok blok--izbran' : 'video blok'}>
      {/* Без заявка към чуждия сайт (решение 8): нито плейър, нито картинка. */}
      <div className="blok-video__plochka">
        <svg aria-hidden="true" width="40" height="40" viewBox="0 0 24 24" fill="currentColor">
          <path d="M8 5.5v13l10.5-6.5z" />
        </svg>
        <span>Видео от {imeNaSayta(video)}</span>
      </div>
      <PoleZaNadpis {...props} />
    </NodeViewWrapper>
  );
}

export function ButonIzgled({ node, selected, editor, getPos }: NodeViewProps) {
  const adres = String(node.attrs['adres'] ?? '');

  return (
    <NodeViewWrapper as="p" className={selected ? 'buton blok blok--izbran' : 'buton blok'}>
      <a href={adres || undefined} onClick={(event) => event.preventDefault()} title={adres || 'Без адрес'}>
        {String(node.attrs['tekst'] ?? '') || 'Бутон'}
      </a>
      {editor.isEditable && (
        <button
          type="button"
          className="blok-vrazka"
          onClick={() => {
            const pos = pozitsiya(getPos);

            if (pos !== null) {
              blokove(editor).poiskay?.({ vid: 'buton', pos });
            }
          }}
        >
          Промени бутона
        </button>
      )}
    </NodeViewWrapper>
  );
}

export function GaleriyaIzgled({ node, selected, editor, getPos, updateAttributes }: NodeViewProps) {
  const snimki = (node.attrs['snimki'] as SnimkaVGaleriyata[] | undefined) ?? [];

  return (
    <NodeViewWrapper className={selected ? 'galeriya-blok blok blok--izbran' : 'galeriya-blok blok'}>
      <div className="galeriya">
        {snimki.map((snimka, nomer) => (
          <span key={`${snimka.src}-${nomer}`} className="blok-galeriya__kadar">
            <img src={snimka.src} alt={snimka.alt} draggable={false} />
            {editor.isEditable && (
              <button
                type="button"
                className="blok-galeriya__mahni"
                aria-label={`Махни снимка ${nomer + 1} от галерията`}
                title={snimki.length <= 2 ? 'Галерията е поне от две снимки' : 'Махни снимката'}
                disabled={snimki.length <= 2}
                onClick={() => updateAttributes({ snimki: snimki.filter((_, drug) => drug !== nomer) })}
              >
                ×
              </button>
            )}
          </span>
        ))}
      </div>

      {editor.isEditable && (
        <button
          type="button"
          className="blok-vrazka"
          disabled={snimki.length >= 12}
          onClick={() => {
            const pos = pozitsiya(getPos);

            if (pos !== null) {
              blokove(editor).poiskay?.({ vid: 'snimki', pos });
            }
          }}
        >
          Добави снимки
        </button>
      )}
    </NodeViewWrapper>
  );
}

export function ProduktIzgled({ node, selected }: NodeViewProps) {
  const id = String(node.attrs['id'] ?? '');

  // Цената и видимостта се четат от продукта (решение 7), не от статията.
  const karta = useQuery({
    queryKey: ['blog', 'kartichka', id],
    queryFn: async () => (await vzemiKartichki([id]))[0] ?? null,
    enabled: id !== '',
  });

  return (
    <NodeViewWrapper className={selected ? 'produkt-blok blok blok--izbran' : 'produkt-blok blok'}>
      {karta.isPending ? (
        <span className="blok-produkt__sastoyanie">Зарежда продукта…</span>
      ) : !karta.data ? (
        <span className="blok-produkt__sastoyanie blok-produkt__sastoyanie--greshka">
          Продуктът го няма: няма да се показва в магазина.
        </span>
      ) : (
        <span className="produkt-blok__karta">
          {karta.data.imageMediaAssetId ? (
            <img src={`/media/${karta.data.imageMediaAssetId}/card`} alt="" draggable={false} />
          ) : (
            <span className="blok-produkt__bez-snimka" aria-hidden="true" />
          )}
          <span className="produkt-blok__ime">{karta.data.name}</span>
          {karta.data.price !== null && <span className="produkt-blok__cena">{evro(karta.data.price)}</span>}
          {!karta.data.visible && (
            <span className="blok-produkt__belezhka">Не е публикуван: няма да се показва в магазина.</span>
          )}
        </span>
      )}
    </NodeViewWrapper>
  );
}
