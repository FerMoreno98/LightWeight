import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { OAuthApiService, OAuthAuthorizeParams } from '../../data/oauth-api.service';
import { OAuthAuthorizePage } from './oauth-authorize-page';

async function render(scopes: string[]) {
  const approved: OAuthAuthorizeParams[] = [];
  const api = {
    getAuthorizationInfo: () =>
      of({
        clientId: 'c1',
        clientName: 'Claude',
        redirectUri: 'https://claude.ai/cb',
        redirectHost: 'claude.ai',
        scopes,
        resource: 'https://x.com/api/mcp',
        issuer: 'https://x.com',
      }),
    approveAuthorization: (params: OAuthAuthorizeParams) => {
      approved.push(params);
      return of({ redirectUrl: '#approved' });
    },
  };
  await TestBed.configureTestingModule({
    imports: [OAuthAuthorizePage],
    providers: [
      provideRouter([]),
      { provide: OAuthApiService, useValue: api },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { queryParamMap: convertToParamMap({ client_id: 'c1', scope: scopes.join(' ') }) } },
      },
    ],
  }).compileComponents();
  const fixture = TestBed.createComponent(OAuthAuthorizePage);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const approve = async () => {
    [...el.querySelectorAll('button')].find(b => b.textContent?.includes('Autorizar'))!.click();
    await fixture.whenStable();
  };
  return { fixture, el, approved, approve, checkbox: () => el.querySelector<HTMLInputElement>('input[type=checkbox]') };
}

describe('OAuthAuthorizePage', () => {
  it('grants only reading unless the user allows editing', async () => {
    const { approved, approve, checkbox, el } = await render(['mcp:read', 'training:write']);

    expect(checkbox()!.checked).toBe(false);
    expect(el.querySelector('.badge')!.textContent).toContain('Solo lectura');
    await approve();

    expect(approved[0].scope).toBe('mcp:read');
  });

  it('grants editing when the user ticks it', async () => {
    const { fixture, approved, approve, checkbox, el } = await render(['mcp:read', 'training:write']);

    checkbox()!.click();
    await fixture.whenStable();
    expect(el.querySelector('.badge')!.textContent).toContain('Lectura y edición');
    await approve();

    expect(approved[0].scope).toBe('mcp:read training:write');
  });

  it('does not offer editing when the app does not ask for it', async () => {
    const { approved, approve, checkbox } = await render(['mcp:read']);

    expect(checkbox()).toBeNull();
    await approve();

    expect(approved[0].scope).toBe('mcp:read');
  });
});
