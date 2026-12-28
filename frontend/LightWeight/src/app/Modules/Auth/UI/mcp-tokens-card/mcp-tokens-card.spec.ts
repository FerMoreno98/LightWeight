import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { OAuthApiService } from '../../data/oauth-api.service';
import { PersonalAccessTokensApiService } from '../../data/personal-access-tokens-api.service';
import { McpTokensCard } from './mcp-tokens-card';

const token = (id: string, name: string, scopes: string[]) => ({
  id, name, scopes, tokenPrefix: 'lw_pat_ab', createdAt: '2026-12-01T00:00:00Z',
  expiresAt: null, lastUsedAt: null, revokedAt: null, isActive: true,
});

async function render() {
  const created: unknown[][] = [];
  const api = {
    list: () => of([token('1', 'Lector', ['mcp:read']), token('2', 'Editor', ['mcp:read', 'training:write'])]),
    create: (...args: unknown[]) => {
      created.push(args);
      return of({ ...token('3', 'Nuevo', ['mcp:read']), plainToken: 'lw_pat_x' });
    },
  };
  await TestBed.configureTestingModule({
    imports: [McpTokensCard],
    providers: [
      { provide: PersonalAccessTokensApiService, useValue: api },
      { provide: OAuthApiService, useValue: { listConnections: () => of([]) } },
    ],
  }).compileComponents();
  const fixture = TestBed.createComponent(McpTokensCard);
  await fixture.whenStable();
  // The first load is not awaited by Angular
  await fixture.componentInstance.load();
  await fixture.whenStable();
  return { fixture, card: fixture.componentInstance, el: fixture.nativeElement as HTMLElement, created };
}

describe('McpTokensCard', () => {
  it('creates read-only tokens unless editing is allowed, and turns it off again afterwards', async () => {
    const { fixture, card, el, created } = await render();

    card.newName = 'Uno';
    await card.create();
    await fixture.whenStable();
    el.querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    await fixture.whenStable();
    card.newName = 'Dos';
    await card.create();

    expect(created).toEqual([['Uno', null, false], ['Dos', null, true]]);
    expect(card.allowTrainingWrite).toBe(false);
  });

  it('shows which tokens can edit', async () => {
    const { el } = await render();
    const row = (name: string) => [...el.querySelectorAll('li')].find(li => li.textContent?.includes(name))!;

    expect(row('Editor').textContent).toContain('Puede editar');
    expect(row('Lector').textContent).not.toContain('Puede editar');
  });
});
