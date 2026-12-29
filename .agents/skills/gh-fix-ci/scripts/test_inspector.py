"""Local tests for the Actions inspector. No credentials, subprocesses or network."""
import importlib.util
import json
from pathlib import Path
import unittest
from unittest.mock import patch

PATH = Path(__file__).with_name("inspect_pr_checks.py")
spec = importlib.util.spec_from_file_location("ci_inspector", PATH)
inspector = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inspector)


class TestInspector(unittest.TestCase):
    def test_current_fields(self):
        calls = []
        def cli(args, cwd):
            calls.append(args)
            fields = args[-1].split(",")
            allowed = "bucket completedAt description event link name startedAt state workflow".split()
            if set(fields) - set(allowed):
                return inspector.GhResult(1, "", "Available fields:\n" + "\n".join(allowed))
            return inspector.GhResult(0, '[{"state":"FAILURE","bucket":"fail"}]', "")
        with patch.object(inspector, "run_gh_command", cli):
            rows = inspector.fetch_checks("7", Path("."))
        self.assertTrue(inspector.is_failing(rows[0]))
        self.assertEqual(len(calls), 1)

    def test_legacy_fields(self):
        responses = [
            inspector.GhResult(1, "", "Available fields:\nname\nconclusion\ndetailsUrl"),
            inspector.GhResult(0, '[{"conclusion":"failure","detailsUrl":"link"}]', ""),
        ]
        with patch.object(inspector, "run_gh_command", side_effect=responses) as cli:
            self.assertTrue(inspector.is_failing(inspector.fetch_checks("7", Path("."))[0]))
            self.assertEqual(cli.call_args.args[0][-1], "name,conclusion,detailsUrl")

    def test_external_check(self):
        url = "https://ci.example.org/build/runs/42"
        with patch.object(inspector, "run_gh_command", side_effect=AssertionError("unexpected CLI call")):
            result = inspector.analyze_check({"link": url}, Path("."), 3, 1)
        self.assertEqual((result["status"], result["detailsUrl"]), ("external", url))

    def test_single_job(self):
        url = "https://github.com/example/project/actions/runs/42/job/71"
        with patch.object(inspector, "fetch_run_metadata", return_value={}), \
             patch.object(inspector, "fetch_job_log", return_value=("error in job 71", "")) as job, \
             patch.object(inspector, "fetch_run_log", return_value=("wrong job", "")) as run:
            result = inspector.analyze_check({"link": url}, Path("."), 8, 1)
        job.assert_called_once_with("71", Path("."))
        run.assert_not_called()
        self.assertEqual(result["logSnippet"], "error in job 71")

    @patch.object(inspector, "fetch_repo_slug", return_value="example/project")
    def test_job_log_with_terminal_escapes(self, slug):
        replies = [
            (1, b"", "the response contains terminal escape sequences"),
            (0, "##[error] \x1b[31mнет файла\x1b[0m\r\n".encode(), ""),
        ]
        with patch.object(inspector, "run_gh_command_raw", side_effect=replies) as gh:
            result = inspector.fetch_check_log("42", "71", Path("."))
        self.assertEqual(result, ("##[error] нет файла\n", "", "ok"))
        self.assertEqual([c.args[0] for c in gh.call_args_list], [
            ["api", "/repos/example/project/actions/jobs/71/logs"],
            ["run", "view", "--repo", "example/project", "--job", "71", "--log-failed"],
        ])

    @patch.object(inspector, "fetch_repo_slug", return_value="example/project")
    def test_unavailable_log_does_not_print_signed_url_or_retry_denied_access(self, slug):
        error = "HTTP 403 https://store.example/log?sig=secret\x07"
        with patch.object(inspector, "run_gh_command_raw", return_value=(1, b"", error)) as gh:
            text, message, status = inspector.fetch_check_log("42", "71", Path("."))
        self.assertEqual(gh.call_count, 1)
        self.assertEqual((text, status), ("", "error"))
        self.assertIn("403", message)
        self.assertNotIn("secret", message)
        self.assertNotIn("\x07", message)

    @patch.object(inspector, "fetch_repo_slug", return_value="example/project")
    def test_empty_or_pending_job_fallback_never_reads_sibling_jobs(self, slug):
        for reply, expected in [((0, b"", ""), "error"), ((1, b"", "still in progress"), "pending")]:
            replies = [(1, b"", "Terminal escape sequences"), reply]
            with patch.object(inspector, "run_gh_command_raw", side_effect=replies) as gh, \
                 patch.object(inspector, "fetch_run_log", side_effect=AssertionError("wrong job")):
                self.assertEqual(inspector.fetch_check_log("42", "71", Path("."))[2], expected)
            self.assertEqual(gh.call_count, 2)

    def test_marker_survives_short_window(self):
        snippet = inspector.extract_failure_snippet("one\nerror here\na\nb\nc", 1, 5)
        self.assertEqual(snippet, "error here")

    def test_cancelled(self):
        self.assertTrue(inspector.is_failing({"bucket": "cancel"}))
        self.assertFalse(inspector.is_failing({"bucket": "pending"}))

    def test_pending_is_not_a_pass(self):
        result = inspector.GhResult(8, json.dumps([{"bucket": "pending"}]), "")
        with patch.object(inspector, "run_gh_command", return_value=result):
            self.assertEqual(inspector.fetch_checks("9", Path(".")), [{"bucket": "pending"}])

    def test_nonfailing_status_and_json(self):
        from contextlib import redirect_stdout
        from io import StringIO
        from types import SimpleNamespace

        args = SimpleNamespace(repo=".", pr="7", json=True)
        for rows, code, status in [
            ([], 1, "no_checks"),
            ([{"bucket": "pending"}], 8, "pending"),
            ([{"bucket": "pass"}], 0, "no_failures"),
        ]:
            with patch.object(inspector, "parse_args", return_value=args), \
                 patch.object(inspector, "find_git_root", return_value=Path(".")), \
                 patch.object(inspector, "ensure_gh_available", return_value=True), \
                 patch.object(inspector, "fetch_checks", return_value=rows), \
                 redirect_stdout(StringIO()) as log:
                self.assertEqual(inspector.main(), code)
                self.assertEqual(json.loads(log.getvalue())["status"], status)

    def test_run_without_job(self):
        with patch.object(inspector, "fetch_run_log", return_value=("run failed", "")) as run:
            self.assertEqual(inspector.fetch_check_log("2", None, Path(".")), ("run failed", "", "ok"))
        run.assert_called_once_with("2", Path("."))

    def test_unavailable_job_does_not_pick_another(self):
        for message, expected in [("still in progress", "pending"), ("access denied", "error")]:
            with patch.object(inspector, "fetch_job_log", return_value=("", message)), \
                 patch.object(inspector, "fetch_run_log", side_effect=AssertionError("wrong scope")):
                self.assertEqual(inspector.fetch_check_log("2", "3", Path("."))[2], expected)

    def test_unavailable_fields(self):
        from contextlib import redirect_stderr
        from io import StringIO

        result = inspector.GhResult(1, "", "Available fields:\nname\nlink")
        with patch.object(inspector, "run_gh_command", return_value=result), redirect_stderr(StringIO()):
            self.assertIsNone(inspector.fetch_checks("8", Path(".")))


if __name__ == "__main__":
    unittest.main()
