import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-public-content',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Public content</h1>
    <p class="lead">Anyone can read this page — no sign-in, no token, no call to the Identity Provider.</p>

    <section class="card">
      <h2>📰 Community notice board</h2>
      <ul>
        <li>Monthly Angular meetup — first Thursday of every month.</li>
        <li>Call for speakers for the spring .NET conference is open.</li>
        <li>New venue partnership with the City Library Auditorium.</li>
      </ul>
    </section>

    <section class="card">
      <h2>What you are seeing</h2>
      @if (auth.isAuthenticated()) {
        <p>You happen to be signed in, but this page would look exactly the same if you were not.</p>
      } @else {
        <p>You are browsing anonymously. Try <a routerLink="/private">Private content</a> to trigger sign-in.</p>
      }
    </section>
  `,
})
export class PublicContent {
  protected readonly auth = inject(AuthService);
}
