// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHouseReturnComponent } from '@cogiart/common/house-return';
import { routes } from './app.routes';

describe('routes', () => {
  it('answers /from-house first, at once and without a guard', () => {
    expect(routes[0]).toEqual({ path: 'from-house', component: KcHouseReturnComponent });
  });
});
