import { useState } from 'react';
import type { ReactNode } from 'react';
import { Link } from 'react-router';

import type { ProductLinkState } from '../adresNaProduktite';
import { V_KOSHCHETO } from '../api/produkti';
import type { ProductListItem } from '../api/produkti';
import { Vapros } from '../components/Vapros';
import { useIztrivane } from '../hooks/useIztrivane';
import { useMestene } from '../hooks/useMestene';
import { useVrashtane } from '../hooks/useVrashtane';
import { imaStranicaVMagazina, kamProdukt } from '../vitrina';

interface ProduktDeystviyaProps {
  product: ProductListItem;
  canWrite: boolean;
  /** Носи списъка до формата, за да се върне „Отказ“ в него. */
  linkState: ProductLinkState;
  /** Съобщението за човека; редът след малко го няма в списъка. */
  onDone: (saobshtenie: string) => void;
  onError: (greshka: unknown) => void;
}

/**
 * Редът с ID и действията под името на продукта (Р179).
 *
 * Гледа се състоянието на самия РЕД, не избраният таб: докато новите редове
 * пътуват, на екрана стоят старите.
 */
export function ProduktDeystviya(props: ProduktDeystviyaProps) {
  const { product, canWrite } = props;
  const vKoshcheto = product.status === V_KOSHCHETO;

  // На редактора сървърът отказва всичко останало с 403.
  if (!canWrite) {
    return (
      <Lenta product={product} variant="chetene">
        {!vKoshcheto && <Pregled product={product} />}
      </Lenta>
    );
  }

  return vKoshcheto ? <VKoshcheto {...props} /> : <IzvanKoshcheto {...props} />;
}

interface LentaProps {
  product: ProductListItem;
  /** Колко надписа има: от това зависи най-малката ширина на колоната. */
  variant: 'vsichki' | 'koshche' | 'chetene';
  busy?: boolean;
  children?: ReactNode;
}

function Lenta({ product, variant, busy = false, children }: LentaProps) {
  return (
    <div
      className={`prod-deystviya prod-deystviya--${variant}`}
      aria-busy={busy}
      // Едно място за всички: докато действието пътува, редът не приема второ.
      onClickCapture={
        busy
          ? (event) => {
              event.preventDefault();
              event.stopPropagation();
            }
          : undefined
      }
    >
      <span className="prod-deystviya__id">ID: {product.number}</span>
      {children}
    </div>
  );
}

function IzvanKoshcheto({ product, linkState, onDone, onError }: ProduktDeystviyaProps) {
  const [pita, setPita] = useState(false);

  const mestene = useMestene({
    onSuccess: ({ moved }) => {
      setPita(false);
      onDone(
        moved > 0
          ? `„${product.name}“ е преместен в кошчето.`
          : `„${product.name}“ вече го няма или е в кошчето.`,
      );
    },
    onError: (greshka) => {
      setPita(false);
      onError(greshka);
    },
  });

  return (
    <>
      <Lenta product={product} variant="vsichki" busy={mestene.isPending}>
        <Link
          to={`/produkti/${product.id}`}
          state={linkState}
          aria-label={`Редактиране: ${product.name}`}
        >
          Редактиране
        </Link>

        <Neaktivno ime="Бързо редактиране" product={product} prichina="Предстои" />

        <button
          type="button"
          className="prod-deystviya__opasno"
          aria-label={`Изтриване: ${product.name}`}
          onClick={() => setPita(true)}
        >
          Изтриване
        </button>

        <Pregled product={product} />

        <Link
          to={`/produkti/nov/kopie/${product.id}`}
          state={linkState}
          aria-label={`Дублиране: ${product.name}`}
        >
          Дублиране
        </Link>
      </Lenta>

      {pita && (
        <Vapros
          title={`Преместване на „${product.name}“ в кошчето`}
          text="Спира да се вижда в магазина. Можеш да го върнеш от „Кошче“, като чернова."
          confirmLabel="Премести"
          busy={mestene.isPending}
          onConfirm={() => mestene.mutate([product.id])}
          onClose={() => setPita(false)}
        />
      )}
    </>
  );
}

function VKoshcheto({ product, onDone, onError }: ProduktDeystviyaProps) {
  const [pita, setPita] = useState(false);

  const varni = useVrashtane({
    onSuccess: (varnat) => onDone(`„${varnat.name}“ е върнат като чернова.`),
    onError,
  });

  const iztriy = useIztrivane({
    onSuccess: ({ deleted }) => {
      setPita(false);
      onDone(
        deleted
          ? `„${product.name}“ е изтрит завинаги.`
          : `„${product.name}“ не може да се изтрие, защото е поръчван или има движение в склада. Преместен е в „Изчерпани“.`,
      );
    },
    onError: (greshka) => {
      setPita(false);
      onError(greshka);
    },
  });

  return (
    <>
      <Lenta product={product} variant="koshche" busy={varni.isPending || iztriy.isPending}>
        <button
          type="button"
          aria-label={`Възстановяване: ${product.name}`}
          onClick={() => varni.mutate(product.id)}
        >
          Възстановяване
        </button>

        <button
          type="button"
          className="prod-deystviya__opasno"
          aria-label={`Изтриване: ${product.name}`}
          onClick={() => setPita(true)}
        >
          Изтриване
        </button>
      </Lenta>

      {pita && (
        <Vapros
          title={`Изтриване на „${product.name}“ завинаги`}
          text="Продуктът и вариантите му се изтриват и не могат да се върнат. Ако е поръчван или има движение в склада, отива в „Изчерпани“."
          confirmLabel="Изтрий завинаги"
          busy={iztriy.isPending}
          onConfirm={() => iztriy.mutate(product.id)}
          onClose={() => setPita(false)}
        />
      )}
    </>
  );
}

function Pregled({ product }: { product: ProductListItem }) {
  if (!imaStranicaVMagazina(product.status)) {
    return (
      <Neaktivno
        ime="Преглед"
        product={product}
        prichina="Свален е от продажба и няма страница в магазина"
      />
    );
  }

  return (
    <a
      href={kamProdukt(product.slug)}
      target="_blank"
      rel="noreferrer"
      aria-label={`Преглед: ${product.name}`}
    >
      Преглед
    </a>
  );
}

interface NeaktivnoProps {
  ime: string;
  product: ProductListItem;
  prichina: string;
}

/**
 * `aria-disabled`, не `disabled`: такъв бутон получава фокус и причината стига
 * и до човек с клавиатура.
 */
function Neaktivno({ ime, product, prichina }: NeaktivnoProps) {
  return (
    <button
      type="button"
      aria-disabled="true"
      aria-label={`${ime}: ${product.name}`}
      title={prichina}
    >
      {ime}
    </button>
  );
}
