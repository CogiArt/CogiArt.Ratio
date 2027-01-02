// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Build identity compiled into this bundle. The committed values mark a development build; the build of a release
 * (deploy/server/build-release.sh of CogiArt.Common) replaces this file with its version and its commit as the build key.
 */
import { DEV_BUILD_KEY } from './app/domain/constants/source-code.constants';

export const BUILD_INFO_VALUE = { version: '0.0.0', buildKey: DEV_BUILD_KEY };
