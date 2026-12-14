import { Directive, ElementRef, afterNextRender, inject } from '@angular/core';

/** Leva o foco (e a rolagem) ao elemento quando ele aparece. */
@Directive({ selector: '[appFocoInicial]' })
export class FocoInicial {
  constructor() {
    const elemento = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender(() => elemento.focus());
  }
}
