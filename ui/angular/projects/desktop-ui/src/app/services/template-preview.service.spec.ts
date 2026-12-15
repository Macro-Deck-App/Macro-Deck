import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ApiService, LocalizationService } from '@shared';
import { TemplatePreviewApiService } from './template-preview.service';

describe('TemplatePreviewApiService', () => {
  let api: jasmine.SpyObj<ApiService>;
  let service: TemplatePreviewApiService;

  beforeEach(() => {
    api = jasmine.createSpyObj<ApiService>('ApiService', ['renderTemplate']);
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        { provide: ApiService, useValue: api },
        { provide: LocalizationService, useValue: { translateKey: (key: string) => key } },
      ],
    });
    service = TestBed.inject(TemplatePreviewApiService);
  });

  it('passes on what the host says about the updates of a template variable', async () => {
    api.renderTemplate.and.resolveTo(
      { success: true, rendered: '57', value: '57', followsChanges: false, isRandom: true });

    const preview = await service.previewTemplateVariable('{{ math.random 1 101 }}', 'global', undefined,
      { resultType: 'numeric' });

    expect(preview.followsChanges).toBeFalse();
    expect(preview.isRandom).toBeTrue();
  });

  it('makes no claim about updates when the host does not answer it', async () => {
    api.renderTemplate.and.resolveTo({ success: true, rendered: '57', value: '57' });

    const preview = await service.previewTemplateVariable('57', 'global', undefined, { resultType: 'numeric' });

    expect(preview.followsChanges).not.toBeDefined();
    expect(preview.isRandom).not.toBeDefined();
  });
});
