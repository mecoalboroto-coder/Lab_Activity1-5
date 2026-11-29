# ITSD81 Lab 6: Test Execution Record

Environment: C#/.NET 8, xUnit, PostgreSQL test database `equipment_borrowing_test`, fixed date D = 2026-11-10.
Full run: `docs/lab6/test-run.txt` (60 passed, 0 failed, 0 skipped). Commit 8f72383 on branch lab6-work.
Status is "Passed" only where the test ran in that run with its assertions enabled.

| Test case | Actual test implementation | Tests | Expected result | Observed result | Status | Defect | Correction / retest | Evidence |
|---|---|---|---|---|---|---|---|---|
| TC6-U01 | TC6_U01_*.cs | 2 | 200 with seven items, then [] | As expected | Passed | None | n/a | test-run.txt |
| TC6-U02 | TC6_U02_*.cs | 2 | E2/E3/E6/E7 only, then [] | As expected | Passed | None | n/a | test-run.txt |
| TC6-U03 | TC6_U03_*.cs | 1 | 201, Location, 200, one S4/E2 row | As expected | Passed | None | n/a | test-run.txt |
| TC6-U04 | TC6_U04_*.cs | 1 | Active = E1/E4/E5, E3 excluded | As expected | Passed | None | n/a | test-run.txt |
| TC6-U05 | TC6_U05_*.cs | 1 | 200 Returned dated D, repeat 409 | As expected | Passed | None | n/a | test-run.txt |
| TC6-U06 | TC6_U06_*.cs | 1 | 201 two borrowings, both items unavailable | As expected | Passed | None | n/a | test-run.txt |
| TC6-U07 | TC6_U07_*.cs | 4 | S1 history, S4 [], missing 404 | As expected | Passed | None | n/a | test-run.txt |
| TC6-U08 | TC6_U08_*.cs | 5 | E1/E3 history, E2 [], missing 404 | As expected | Passed | None | n/a | test-run.txt |
| TC6-U09 | TC6_U09_*.cs | 10 | Search, filters, sort, ID tie-break | As expected after test fix | Passed | D-001 | Test corrected, retest 27/27 at that point, now in 60/60 | test-run.txt |
| TC6-U12 | TC6_U12_*.cs | 1 | 201, ID, Location, eligible=true, durable row | As expected | Passed | None | n/a | test-run.txt |
| TC6-U13 | TC6_U13_*.cs | 1 | Edited fields, same identity and loans | As expected | Passed | None | n/a | test-run.txt |
| TC6-U14 | TC6_U14_*.cs | 1 | Restrict, 409 issue, return, permit, 201 issue | As expected | Passed | None | n/a | test-run.txt |
| TC6-U15 | TC6_U15_*.cs | 1 | 201 available, duplicate 409 | As expected | Passed | None | n/a | test-run.txt |
| TC6-U16 | TC6_U16_*.cs | 1 | Description edit keeps unavailable and history | As expected | Passed | None | n/a | test-run.txt |
| TC6-E01 | TC6_E01_*.cs | 4 | API 409 on variants, PostgreSQL rejects bypass | As expected | Passed | None | n/a | test-run.txt |
| TC6-E02 | TC6_E02_*.cs | 4 | Exactly three allowed, over-limit 409, no partial writes | As expected | Passed | None | n/a | test-run.txt |
| TC6-E03 | TC6_E03_*.cs | 7 | 400/404/405/409, safe bodies, state unchanged | As expected | Passed | None | n/a | test-run.txt |
| TC6-E04 | TC6_E04_*.cs | 2 | Fault after write reached, safe 500, fresh state identical | As expected | Passed | None | n/a | test-run.txt |
| TC6-E05 | TC6_E05_*.cs | 3 | Stale 409, DB rejects second active row, one 201 and one 409 when simultaneous | As expected | Passed | None | n/a | test-run.txt |
| TC6-E06 | TC6_E06_*.cs | 3 | Null clears optional fields, invalid/protected 400, duplicate 409 | As expected | Passed | None | n/a | test-run.txt |
| TC6-E07 | TC6_E07_*.cs | 4 | Unreachable, safe 500, unknown outcome, no retry | As expected (simulated transport, see README limits) | Passed | None | n/a | test-run.txt |
| TC6-E08 automated | TC6_E08_*.cs | 1 | Fresh connections after disposed contexts | As expected after test fix | Passed | D-002 | Column name corrected, retest 1/1, now in 60/60 | test-run.txt |
| TC6-E08 restart | Supervised manual check, real API process on port 5171 | n/a | Same state after stop and restart | Returned borrowing 5 identical over HTTP and fresh psql after restart | Passed (manual) | None | n/a | docs/lab6/manual-evidence.md |
| MA6-01 | Manual: desktop with API stopped and PostgreSQL table lock delay | n/a | Responsive UI, loading state, understandable unreachable handling | Unreachable message with old data kept, recovered after Refresh; "Loading..." seen, Students switched right away; 15 s client timeout message seen and cleared after Refresh | Passed (manual) | None | n/a | docs/lab6/manual-evidence.md (screenshots viewed in session, not stored) |
| MA6-02 | Manual: API alone, OpenAPI, cross-client, source inspection | n/a | Independent API, consistent OpenAPI, UI refreshes | API ran without the desktop; 11 OpenAPI paths match; ST-820 created via API appeared in desktop after Refresh; desktop has no database or server references | Passed (manual) | None | n/a | docs/lab6/manual-evidence.md (screenshots viewed in session, not stored) |

## Notes and limits
- MA6-01: a stale red message was visible next to "Loading..." in one screenshot (cosmetic, cause not established). Window A log lines near the lock were not checked. The 15 s timeout is source evidence (App.axaml.cs line 55), not a separately timed observation.
- MA6-02: the OpenAPI comparison is at path level only, not methods, bodies or response codes.
- E07 uses a handler test double: it proves client behavior, not a real network failure or a crash during commit.
- E04 injects one fault point, after SaveChanges and before Commit.

## All 60 passed tests (from test-run.txt)
- TC6_E01_NormalizedUniqueness.Equipment_code_case_and_whitespace_variants_are_rejected_with_409_and_change_nothing
- TC6_E01_NormalizedUniqueness.PostgreSQL_itself_rejects_a_duplicate_equipment_identifier_that_bypasses_the_API
- TC6_E01_NormalizedUniqueness.PostgreSQL_itself_rejects_a_duplicate_student_number_that_bypasses_the_API
- TC6_E01_NormalizedUniqueness.Student_number_case_and_whitespace_variants_are_rejected_with_409_and_change_nothing
- TC6_E02_LimitBoundaries.S1_with_one_active_can_check_out_E2_and_E6_together_to_reach_exactly_three
- TC6_E02_LimitBoundaries.S3_at_exactly_three_cannot_borrow_a_fourth_item_singly
- TC6_E02_LimitBoundaries.S3_with_two_active_can_borrow_E2_singly_to_reach_exactly_three
- TC6_E02_LimitBoundaries.S3_with_two_active_cannot_check_out_two_more_and_nothing_is_partly_written
- TC6_E03_ProtocolErrors.Business_conflicts_return_409_conflict_and_change_nothing
- TC6_E03_ProtocolErrors.Invalid_and_non_future_dates_return_400
- TC6_E03_ProtocolErrors.Invalid_missing_wrong_type_and_protected_fields_return_400
- TC6_E03_ProtocolErrors.Malformed_JSON_and_empty_bodies_return_400_invalid_request
- TC6_E03_ProtocolErrors.Missing_resources_return_404_not_found
- TC6_E03_ProtocolErrors.Unknown_routes_return_404_not_found
- TC6_E03_ProtocolErrors.Unsupported_methods_on_known_routes_return_405_method_not_allowed
- TC6_E04_PostgresRollback.Control_same_probe_without_a_fault_commits_and_still_observes_the_uncommitted_write
- TC6_E04_PostgresRollback.Fault_after_write_and_before_commit_returns_safe_500_and_leaves_fresh_state_identical
- TC6_E05_StaleAndConflictingState.A_stale_request_after_another_context_issued_E2_returns_409_and_leaves_E6_untouched
- TC6_E05_StaleAndConflictingState.PostgreSQL_itself_rejects_a_second_active_row_for_the_same_item
- TC6_E05_StaleAndConflictingState.Two_simultaneous_requests_for_E2_give_exactly_one_201_and_one_409
- TC6_E06_OptionalAndProtectedFields.Blank_protected_and_duplicate_updates_are_rejected_and_leave_rows_unchanged
- TC6_E06_OptionalAndProtectedFields.Null_contact_clears_the_student_field_and_keeps_history
- TC6_E06_OptionalAndProtectedFields.Null_description_clears_the_equipment_field_and_keeps_availability_and_history
- TC6_E07_TransportAndUncertainOutcome.E07a_unreachable_API_gives_no_HTTP_response_handling_and_no_retry
- TC6_E07_TransportAndUncertainOutcome.E07b_reachable_API_with_controlled_fault_gives_a_received_500_and_no_partial_writes
- TC6_E07_TransportAndUncertainOutcome.E07c_lost_acknowledgement_after_a_real_commit_is_reported_unknown_not_retried_and_verified_fresh
- TC6_E07_TransportAndUncertainOutcome.E07c_server_reported_outcome_unknown_body_maps_to_OutcomeUnknown_client_mapping_only
- TC6_E08_FreshConnections.Created_issued_and_returned_state_survives_disposed_contexts_and_is_read_on_fresh_connections
- TC6_U01_Catalog.Empty_catalog_returns_200_and_an_empty_array
- TC6_U01_Catalog.Seeded_catalog_returns_exactly_seven_items_and_changes_nothing
- TC6_U02_AvailableFiltering.Available_true_returns_empty_array_when_nothing_is_available
- TC6_U02_AvailableFiltering.Available_true_returns_only_E2_E3_E6_E7_and_excludes_E1_E4_E5
- TC6_U03_SingleBorrowing.Borrowing_E2_by_S4_returns_201_Location_active_record_and_persists_one_row
- TC6_U04_ActiveBorrowings.Status_Active_returns_exactly_E1_E4_E5_with_correct_students_and_excludes_returned_E3
- TC6_U05_ReturnAndHistory.Returning_S1_E1_sets_Returned_dated_D_keeps_the_record_and_a_repeat_returns_409_unchanged
- TC6_U06_AtomicMultiItemSuccess.Checkout_of_E2_and_E6_by_S4_creates_two_active_records_and_makes_both_items_unavailable
- TC6_U07_StudentHistory.Missing_student_returns_404_with_a_safe_error_body
- TC6_U07_StudentHistory.S1_history_has_active_E1_and_returned_E3_only
- TC6_U07_StudentHistory.S4_with_no_borrowings_returns_200_and_an_empty_array
- TC6_U07_StudentHistory.Student_lookup_by_id_works_for_existing_and_missing_students
- TC6_U08_EquipmentHistory.E1_history_is_one_active_record_of_S1
- TC6_U08_EquipmentHistory.E2_with_no_borrowings_returns_200_and_an_empty_array
- TC6_U08_EquipmentHistory.E3_history_is_one_returned_record_of_S1
- TC6_U08_EquipmentHistory.Equipment_lookup_by_id_returns_the_item
- TC6_U08_EquipmentHistory.Missing_equipment_returns_404_for_history_and_for_lookup
- TC6_U09_SearchAndOrdering.Both_sort_fields_and_directions_are_ordered_with_an_ascending_ID_tiebreak
- TC6_U09_SearchAndOrdering.Combined_criteria_apply_together
- TC6_U09_SearchAndOrdering.Reset_with_no_criteria_restores_the_full_default_ordered_list
- TC6_U09_SearchAndOrdering.Search_by_equipment_name_is_case_insensitive_and_partial
- TC6_U09_SearchAndOrdering.Search_by_student_name_is_case_insensitive_and_partial
- TC6_U09_SearchAndOrdering.Search_by_student_number_is_case_insensitive_and_partial
- TC6_U09_SearchAndOrdering.Search_with_no_match_returns_200_and_an_empty_array
- TC6_U09_SearchAndOrdering.Searching_filtering_and_sorting_never_change_any_data
- TC6_U09_SearchAndOrdering.Status_filters_return_the_correct_sets
- TC6_U09_SearchAndOrdering.Wildcard_characters_in_the_search_text_are_matched_literally
- TC6_U12_RegisterStudent.Registering_ST_500_returns_201_with_generated_ID_Location_default_eligible_and_a_durable_row
- TC6_U13_UpdateStudent.Updating_S1_changes_name_and_contact_but_keeps_identity_and_borrowing_relationships
- TC6_U14_EligibilityTransitions.Restrict_S1_then_issue_is_refused_return_still_works_then_permit_and_issue_succeeds
- TC6_U15_RegisterEquipment.Registering_EQ_008_returns_201_available_by_default_and_a_duplicate_EQ_001_returns_409
- TC6_U16_UpdateEquipment.Editing_the_description_of_borrowed_E1_keeps_it_unavailable_and_keeps_its_history

