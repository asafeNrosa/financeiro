import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HealthApi } from '../../core/health-api';

type SituacaoDoServidor = 'consultando' | 'no-ar' | 'fora-do-ar';

@Component({
  selector: 'app-inicio',
  templateUrl: './inicio.html',
  styleUrl: './inicio.css',
})
export class Inicio {
  private readonly healthApi = inject(HealthApi);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly servidor = signal<SituacaoDoServidor>('consultando');

  constructor() {
    this.consultarServidor();
  }

  protected consultarServidor(): void {
    this.servidor.set('consultando');
    this.healthApi
      .consultar()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (saude) => this.servidor.set(saude.status === 'ok' ? 'no-ar' : 'fora-do-ar'),
        error: () => this.servidor.set('fora-do-ar'),
      });
  }
}
