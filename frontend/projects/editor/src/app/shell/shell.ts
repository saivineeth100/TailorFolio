import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `
    @if (!outlet.isActivated) {
      <p class="workspace-loading" role="status">Loading TailorFolio...</p>
    }
    <router-outlet #outlet="outlet" />
  `,
})
export class Shell {}
