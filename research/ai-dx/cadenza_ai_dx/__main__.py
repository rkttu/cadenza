import argparse
from dataclasses import asdict
import json
from pathlib import Path
import xml.etree.ElementTree as ET
import zipfile

from .candidate import verify_candidate
from .grader import grade_record, replay
from .pilot import verify_pilot_sources
from .protocol import OfflineStudy, verify_registration


def main() -> None:
    parser = argparse.ArgumentParser(description="Verify candidate artifacts and inspect synthetic pilot evidence offline.")
    commands = parser.add_subparsers(dest="command", required=True)
    verify = commands.add_parser("verify-candidate")
    verify.add_argument("directory", type=Path)
    verify.add_argument("--summary", type=Path)
    registration = commands.add_parser("verify-registration")
    registration.add_argument("path", type=Path)
    replay_command = commands.add_parser("replay")
    replay_command.add_argument("--config", required=True, type=Path)
    replay_command.add_argument("--cases", required=True, type=Path)
    grade = commands.add_parser("grade-record")
    grade.add_argument("--observations", required=True, type=Path)
    grade.add_argument("--rubric", required=True, type=Path)
    sources = commands.add_parser("verify-pilot-sources")
    sources.add_argument("--cases", required=True, type=Path)
    sources.add_argument("--source-root", required=True, type=Path)
    for command in (replay_command, grade, sources):
        command.add_argument("--candidate", type=Path)
        command.add_argument("--summary", type=Path)
    args = parser.parse_args()

    try:
        if args.command == "verify-candidate":
            output = asdict(verify_candidate(args.directory, args.summary))
        elif args.command == "verify-registration":
            output = verify_registration(args.path)
        else:
            if args.summary and not args.candidate:
                parser.error("--summary requires --candidate")
            candidate = verify_candidate(args.candidate, args.summary) if args.candidate else None
            output = {"sdk_verification": asdict(candidate) if candidate else None}
            if args.command == "verify-pilot-sources":
                output["sources"] = verify_pilot_sources(args.cases, args.source_root, candidate.version if candidate else None)
            elif args.command == "grade-record":
                output["grades"] = [asdict(row) for row in grade_record(args.observations, args.rubric, candidate)]
            else:
                study = OfflineStudy.load(args.config)
                output.update(study_id=study.study_id, config_sha256=study.config_sha256,
                              grades=[asdict(row) for row in replay(args.cases, candidate)])
    except (OSError, ValueError, ET.ParseError, zipfile.BadZipFile) as error:
        parser.exit(1, f"{error}\n")
    print(json.dumps(output, ensure_ascii=True, indent=2))


if __name__ == "__main__":
    main()
