import { ProfileForms } from './profile-forms/profile-forms';
import { Component, signal, computed } from '@angular/core';
import { Workspace } from './workspace/workspace';
import { empty, examples, fork, mira, type Draft } from './workflow';
type Screen = 'home' | 'create' | 'profile' | 'draft' | 'empty';
@Component({
  selector: 'app-editor',
  imports: [Workspace, ProfileForms],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly screen = signal<Screen>('home');
  protected readonly drafts = signal(examples);
  protected readonly profile = signal(mira);
  protected readonly current = signal<number | undefined>(undefined);
  protected readonly active = computed(() => this.drafts().find((d) => d.id === this.current()));

  protected navigate(screen: Screen, id?: number) {
    this.current.set(id);
    this.screen.set(screen);
  }
  protected create(base: string, role: string, company: string, job: string) {
    const source = this.drafts().find((d) => d.id === Number(base)) ?? this.profile();
    const draft = fork(source, this.drafts().length + 1, role.trim(), company.trim(), job);
    this.drafts.update((list) => [...list, draft]);
    this.navigate('draft', draft.id);
  }
  protected update(draft: Draft) {
    this.drafts.update((list) => list.map((item) => (item.id === draft.id ? draft : item)));
  }
  protected clear() {
    this.profile.set(empty);
    this.drafts.set([]);
    this.navigate('profile');
  }
}
