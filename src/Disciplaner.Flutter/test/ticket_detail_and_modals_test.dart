import 'dart:typed_data';
import 'package:disciplaner_flutter/app/theme/neo_theme.dart';
import 'package:disciplaner_flutter/core/models/collaboration_models.dart';
import 'package:disciplaner_flutter/core/models/enums.dart';
import 'package:disciplaner_flutter/core/models/project_models.dart';
import 'package:disciplaner_flutter/core/models/ticket_models.dart';
import 'package:disciplaner_flutter/features/projects/presentation/project_providers.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/ticket_detail_screen.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/ticket_providers.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/widgets/desktop_create_ticket_dialog.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/widgets/mobile_create_ticket_sheet.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/widgets/mobile_ticket_detail_sheet.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/widgets/file_preview_dialog.dart';
import 'package:disciplaner_flutter/features/tickets/presentation/widgets/split_inspector_panel.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:disciplaner_flutter/l10n/app_localizations.dart';

void main() {
  setUpAll(() {
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  final sampleTicket = TicketDto(
    id: 'ticket-14',
    projectId: 'proj-1',
    projectKey: 'DISC',
    ticketNumber: 14,
    ticketRef: 'DISC-14',
    title: 'Déclinaison affichage urbain 4x3 & abribus',
    description: 'Adaptation des visuels clés pour le déploiement national.',
    type: TicketType.task,
    priority: CardPriority.high,
    storyPoints: 5,
    dueDate: DateTime(2025, 5, 24),
    status: const TicketStatusDto(
      id: 'status-1',
      projectId: 'proj-1',
      name: 'En cours',
      color: '#F59E0B',
      order: 1,
      category: StatusCategory.inProgress,
    ),
    reporterId: 'user-1',
    reporterName: 'Alexandre M.',
    assigneeId: 'user-1',
    assigneeName: 'Alexandre M.',
    createdAt: DateTime(2025, 5, 10),
    labels: [
      LabelDto(
        id: 'label-1',
        name: 'Design',
        color: '#8B5CF6',
        createdAt: DateTime.now(),
      ),
    ],
  );

  final sampleComments = [
    CommentDto(
      id: 'c-1',
      cardId: 'ticket-14',
      authorId: 'user-2',
      authorName: 'Clara D.',
      content: 'Gabarits Clear Channel validés avec la régie.',
      createdAt: DateTime.now().subtract(const Duration(hours: 2)),
    ),
  ];

  final sampleAttachments = [
    AttachmentDto(
      id: 'att-1',
      fileName: 'maquette_urbaine_v1.fig',
      contentType: 'application/octet-stream',
      sizeBytes: 142 * 1024 * 1024,
      uploadedById: 'user-1',
      uploadedByName: 'Alexandre M.',
      uploadedAt: DateTime.now(),
    ),
  ];

  final sampleHistory = [
    TicketHistoryEntryDto(
      id: 'h-1',
      kind: 'Statut',
      oldValue: 'À faire',
      newValue: 'En cours',
      actorId: 'user-1',
      actorName: 'Alexandre M.',
      occurredAt: DateTime.now().subtract(const Duration(days: 1)),
    ),
  ];

  group('DesktopCreateTicketDialog Widget Test', () {
    testWidgets('DesktopCreateTicketDialog renders and handles title input', (tester) async {
      await tester.binding.setSurfaceSize(const Size(1200, 800));

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            projectsListProvider.overrideWith((ref) async => [
                  ProjectSummaryDto(
                    id: 'proj-1',
                    name: 'Projet Disciplan',
                    key: 'DISC',
                    description: 'Description',
                    ticketCount: 10,
                    sprintCount: 2,
                    createdAt: DateTime.now(),
                    requestingUserRole: MemberRole.admin,
                    isOwner: true,
                  ),
                ]),
          ],
          child: MaterialApp(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            home: const Scaffold(
              body: DesktopCreateTicketDialog(initialProjectId: 'proj-1'),
            ),
          ),
        ),
      );

      await tester.pumpAndSettle();

      expect(find.text('Nouvelle tâche'), findsOneWidget);
      expect(find.text('Créer la tâche'), findsOneWidget);
      expect(find.text('Créer une autre tâche'), findsOneWidget);

      // Saisie du titre
      final titleField = find.widgetWithText(TextField, 'Titre de la tâche...');
      expect(titleField, findsOneWidget);
      await tester.enterText(titleField, 'Mon nouveau ticket');
      await tester.pump();

      expect(find.text('Mon nouveau ticket'), findsOneWidget);
    });
  });

  group('MobileCreateTicketSheet Widget Test', () {
    testWidgets('MobileCreateTicketSheet renders quick metadata and shortcuts', (tester) async {
      await tester.binding.setSurfaceSize(const Size(400, 850));

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            projectsListProvider.overrideWith((ref) async => [
                  ProjectSummaryDto(
                    id: 'proj-1',
                    name: 'Projet Disciplan',
                    key: 'DISC',
                    description: 'Description',
                    ticketCount: 10,
                    sprintCount: 2,
                    createdAt: DateTime.now(),
                    requestingUserRole: MemberRole.admin,
                    isOwner: true,
                  ),
                ]),
          ],
          child: MaterialApp(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            home: const Scaffold(
              body: MobileCreateTicketSheet(initialProjectId: 'proj-1'),
            ),
          ),
        ),
      );

      await tester.pumpAndSettle();

      expect(find.text('Annuler'), findsOneWidget);
      expect(find.text('Créer'), findsOneWidget);
      expect(find.text('MÉTADONNÉES RAPIDES'), findsOneWidget);
      expect(find.text('Assigné à'), findsOneWidget);
      expect(find.text('Projet'), findsOneWidget);

      await tester.drag(find.byType(ListView).first, const Offset(0, -300));
      await tester.pumpAndSettle();
      expect(find.text('Créer une autre tâche ensuite'), findsOneWidget);
    });
  });

  group('SplitInspectorPanel Widget Test', () {
    testWidgets('SplitInspectorPanel renders ticket detail, subtasks, attachments and comments', (tester) async {
      await tester.binding.setSurfaceSize(const Size(1200, 800));

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
            ticketCommentsProvider('ticket-14').overrideWith((ref) async => sampleComments),
            ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => sampleAttachments),
            ticketHistoryProvider('ticket-14').overrideWith((ref) async => sampleHistory),
          ],
          child: MaterialApp(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            home: const Scaffold(
              body: SplitInspectorPanel(ticketId: 'ticket-14'),
            ),
          ),
        ),
      );

      await tester.pumpAndSettle();

      expect(find.text('DISC-14'), findsOneWidget);
      expect(find.text('Déclinaison affichage urbain 4x3 & abribus'), findsOneWidget);
      expect(find.text('Adaptation des visuels clés pour le déploiement national.'), findsOneWidget);
      expect(find.text('Sous-tâches & Livrables'), findsOneWidget);
      expect(find.text('Pièces jointes'), findsOneWidget);
      expect(find.text('maquette_urbaine_v1.fig'), findsOneWidget);

      await tester.drag(find.byType(ListView).first, const Offset(0, -300));
      await tester.pumpAndSettle();
      expect(find.text('Commentaires'), findsOneWidget);
      expect(find.text('Historique'), findsOneWidget);
      expect(find.text('Clara D.'), findsOneWidget);
      expect(find.text('Gabarits Clear Channel validés avec la régie.'), findsOneWidget);
    });
  });

  group('TicketDetailScreen Desktop Page Test', () {
    testWidgets('TicketDetailScreen renders a two-column standalone desktop layout', (tester) async {
      tester.view.devicePixelRatio = 1.0;
      await tester.binding.setSurfaceSize(const Size(1400, 900));

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            ticketByRefProvider('DISC-14').overrideWith((ref) async => sampleTicket),
            ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
            ticketCommentsProvider('ticket-14').overrideWith((ref) async => sampleComments),
            ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => sampleAttachments),
            ticketHistoryProvider('ticket-14').overrideWith((ref) async => sampleHistory),
          ],
          child: MaterialApp(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            home: const TicketDetailScreen(ticketRef: 'DISC-14'),
          ),
        ),
      );

      await tester.pumpAndSettle();

      // Page desktop : titre, propriétés (colonne latérale) et activité
      // (colonne principale) sont visibles simultanément, sans défilement.
      expect(find.text('Déclinaison affichage urbain 4x3 & abribus'), findsOneWidget);
      expect(find.text('Priorité'), findsWidgets);
      expect(find.text('Commentaires'), findsOneWidget);
    });
  });

  group('MobileTicketDetailSheet Widget Test', () {
    testWidgets('MobileTicketDetailSheet renders mobile header, properties grid, checklist and composer', (tester) async {
      await tester.binding.setSurfaceSize(const Size(400, 1400));

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
            ticketCommentsProvider('ticket-14').overrideWith((ref) async => sampleComments),
            ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => sampleAttachments),
            ticketHistoryProvider('ticket-14').overrideWith((ref) async => sampleHistory),
          ],
          child: MaterialApp(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            home: const Scaffold(
              body: MobileTicketDetailSheet(ticketId: 'ticket-14'),
            ),
          ),
        ),
      );

      await tester.pumpAndSettle();

      expect(find.text('Détail Ticket'), findsOneWidget);
      expect(find.text('DISC-14'), findsOneWidget);
      expect(find.text('Déclinaison affichage urbain 4x3 & abribus'), findsOneWidget);
      expect(find.text('ASSIGNÉ'), findsOneWidget);
      expect(find.text('ÉCHÉANCE'), findsOneWidget);

      await tester.drag(find.byType(ListView).first, const Offset(0, -300));
      await tester.pumpAndSettle();
      expect(find.text('Sous-tâches'), findsOneWidget);

      await tester.drag(find.byType(ListView).first, const Offset(0, -300));
      await tester.pumpAndSettle();
      expect(find.text('Pièces jointes'), findsOneWidget);

      await tester.drag(find.byType(ListView).first, const Offset(0, -300));
      await tester.pumpAndSettle();
      expect(find.text('Échanges récents'), findsOneWidget);
      expect(find.text('Clara D.'), findsOneWidget);
      expect(find.widgetWithText(TextField, 'Ajouter une note...'), findsOneWidget);
    });

    testWidgets('MobileTicketDetailSheet modal keeps the comment composer above the system navigation bar', (tester) async {
      // Simule un téléphone Android 390x844 avec une barre de navigation
      // système de 48px en edge-to-edge (clavier fermé).
      await tester.binding.setSurfaceSize(const Size(390, 844));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      Future<void> pumpApp(Widget home) async {
        await tester.pumpWidget(
          MediaQuery(
            data: const MediaQueryData(
              size: Size(390, 844),
              padding: EdgeInsets.only(top: 24, bottom: 48),
              viewPadding: EdgeInsets.only(top: 24, bottom: 48),
              viewInsets: EdgeInsets.zero,
            ),
            child: ProviderScope(
              overrides: [
                ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
                ticketCommentsProvider('ticket-14').overrideWith((ref) async => sampleComments),
                ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => sampleAttachments),
                ticketHistoryProvider('ticket-14').overrideWith((ref) async => sampleHistory),
              ],
              child: MaterialApp(
                localizationsDelegates: AppLocalizations.localizationsDelegates,
                supportedLocales: AppLocalizations.supportedLocales,
                locale: const Locale('fr'),
                theme: NeoTheme.lightTheme,
                home: home,
              ),
            ),
          ),
        );
      }

      await pumpApp(
        Builder(
          builder: (context) => Scaffold(
            body: Center(
              child: ElevatedButton(
                onPressed: () => MobileTicketDetailSheet.show(context, 'ticket-14'),
                child: const Text('OPEN'),
              ),
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.text('OPEN'));
      await tester.pumpAndSettle();

      // Le bouton d'envoi du composeur doit rester au-dessus de la barre de
      // navigation système (zone 796..844) pour rester visible et cliquable.
      final sendIcon = find.byIcon(Icons.arrow_upward);
      expect(sendIcon, findsOneWidget);
      expect(tester.getRect(sendIcon).bottom, lessThanOrEqualTo(844 - 48));
    });

    testWidgets('MobileTicketDetailSheet clicking on an attachment opens the integrated document viewer', (tester) async {
      await tester.binding.setSurfaceSize(const Size(390, 844));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      final sampleImgAttachment = AttachmentDto(
        id: 'att-mobile-1',
        fileName: 'wireframe_mobile.png',
        contentType: 'image/png',
        sizeBytes: 2048,
        uploadedById: 'user-1',
        uploadedByName: 'Alexandre M.',
        uploadedAt: DateTime.now(),
      );

      final pngBytes = Uint8List.fromList([
        137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82,
        0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0, 31, 21, 196,
        137, 0, 0, 0, 10, 73, 68, 65, 84, 120, 156, 99, 0, 1, 0, 0,
        5, 0, 1, 13, 10, 45, 180, 0, 0, 0, 0, 73, 69, 78, 68,
        174, 66, 96, 130
      ]);

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
            ticketCommentsProvider('ticket-14').overrideWith((ref) async => const []),
            ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => [sampleImgAttachment]),
            ticketHistoryProvider('ticket-14').overrideWith((ref) async => const []),
            attachmentDownloadProvider('att-mobile-1').overrideWith(
              (ref) async => (pngBytes, 'image/png'),
            ),
          ],
          child: MaterialApp(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            home: const Scaffold(
              body: MobileTicketDetailSheet(ticketId: 'ticket-14'),
            ),
          ),
        ),
      );

      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));

      // Scroll down to the attachments section
      await tester.drag(find.byType(ListView).first, const Offset(0, -600));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));

      // The attachment card is visible
      expect(find.text('wireframe_mobile.png'), findsOneWidget);

      // Tap on the attachment item
      await tester.tap(find.text('wireframe_mobile.png'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));

      // FilePreviewDialog should open in fullscreen
      expect(find.byType(FilePreviewDialog), findsOneWidget);

      // Close it
      await tester.tap(find.byTooltip('Fermer'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));

      expect(find.byType(FilePreviewDialog), findsNothing);
    });
  });

  group('Subtask title navigation', () {
    final subtaskTicket = TicketDto(
      id: 'ticket-15',
      projectId: 'proj-1',
      projectKey: 'DISC',
      ticketNumber: 15,
      ticketRef: 'DISC-15',
      parentTicketId: 'ticket-14',
      title: 'Exporter les fichiers haute définition',
      type: TicketType.subtask,
      priority: CardPriority.medium,
      status: const TicketStatusDto(
        id: 'status-0',
        projectId: 'proj-1',
        name: 'À faire',
        color: '#3B82F6',
        order: 0,
        category: StatusCategory.backlog,
      ),
      reporterId: 'user-1',
      reporterName: 'Alexandre M.',
      createdAt: DateTime(2025, 5, 11),
      labels: const [],
    );

    testWidgets('Clicking a subtask title in SplitInspectorPanel navigates to its ticket page',
        (tester) async {
      await tester.binding.setSurfaceSize(const Size(1200, 800));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      String? navigatedRef;
      final router = GoRouter(
        routes: [
          GoRoute(
            path: '/',
            builder: (context, state) => const Scaffold(
              body: SplitInspectorPanel(ticketId: 'ticket-14'),
            ),
          ),
          GoRoute(
            path: '/tickets/:ref',
            builder: (context, state) {
              navigatedRef = state.pathParameters['ref'];
              return Scaffold(body: Text('TARGET:$navigatedRef'));
            },
          ),
        ],
      );

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
            projectBacklogProvider('proj-1').overrideWith((ref) async => [sampleTicket, subtaskTicket]),
            ticketCommentsProvider('ticket-14').overrideWith((ref) async => const []),
            ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => const []),
            ticketHistoryProvider('ticket-14').overrideWith((ref) async => const []),
          ],
          child: MaterialApp.router(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            routerConfig: router,
          ),
        ),
      );

      await tester.pumpAndSettle();

      final subtaskFinder = find.text('Exporter les fichiers haute définition');
      await tester.ensureVisible(subtaskFinder);
      await tester.tap(subtaskFinder);
      await tester.pumpAndSettle();

      expect(navigatedRef, 'DISC-15');
      expect(find.text('TARGET:DISC-15'), findsOneWidget);
    });

    testWidgets('Clicking a subtask title in MobileTicketDetailSheet navigates to its ticket page',
        (tester) async {
      await tester.binding.setSurfaceSize(const Size(390, 844));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      String? navigatedRef;
      final router = GoRouter(
        routes: [
          GoRoute(
            path: '/',
            builder: (context, state) => const Scaffold(
              body: MobileTicketDetailSheet(ticketId: 'ticket-14'),
            ),
          ),
          GoRoute(
            path: '/tickets/:ref',
            builder: (context, state) {
              navigatedRef = state.pathParameters['ref'];
              return Scaffold(body: Text('TARGET:$navigatedRef'));
            },
          ),
        ],
      );

      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            ticketDetailProvider('ticket-14').overrideWith((ref) async => sampleTicket),
            projectBacklogProvider('proj-1').overrideWith((ref) async => [sampleTicket, subtaskTicket]),
            ticketCommentsProvider('ticket-14').overrideWith((ref) async => const []),
            ticketAttachmentsProvider('ticket-14').overrideWith((ref) async => const []),
            ticketHistoryProvider('ticket-14').overrideWith((ref) async => const []),
          ],
          child: MaterialApp.router(
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            supportedLocales: AppLocalizations.supportedLocales,
            locale: const Locale('fr'),
            theme: NeoTheme.lightTheme,
            routerConfig: router,
          ),
        ),
      );

      await tester.pumpAndSettle();

      await tester.drag(find.byType(ListView).first, const Offset(0, -400));
      await tester.pumpAndSettle();

      final subtaskFinder = find.text('Exporter les fichiers haute définition');
      expect(subtaskFinder, findsOneWidget);
      await tester.tap(subtaskFinder);
      await tester.pumpAndSettle();

      expect(navigatedRef, 'DISC-15');
      expect(find.text('TARGET:DISC-15'), findsOneWidget);
    });
  });
}
