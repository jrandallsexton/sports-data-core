import { render, screen, within } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import CFPBracket from "./CFPBracket";

vi.mock("../../contexts/ThemeContext", () => ({
  useTheme: () => ({ theme: "dark" }),
}));

const team = (seed, name, extra = {}) => ({
  franchiseSeasonId: `fs-${seed}`,
  seed,
  name,
  slug: name.toLowerCase().replace(/\s+/g, "-"),
  logoUrlDark: `https://example.com/${seed}-dark.png`,
  logoUrlLight: `https://example.com/${seed}-light.png`,
  score: null,
  isWinner: false,
  ...extra,
});

const game = (id, overrides = {}) => ({
  contestId: id,
  bowlName: null,
  startDateUtc: "2026-12-19T17:00:00Z",
  isFinal: false,
  team1: null,
  team2: null,
  team1Source: null,
  team2Source: null,
  ...overrides,
});

// 2026 as of the first round: four first-round games set, quarterfinal
// hosts known, semifinals and title game TBD.
const bracket2026 = {
  seasonYear: 2026,
  firstRound: [
    game("fr-1", { team1: team(8, "BYU"), team2: team(9, "Indiana") }),
    game("fr-2", { team1: team(5, "Texas"), team2: team(12, "Boise State") }),
    game("fr-3", { team1: team(7, "Miami"), team2: team(10, "Texas Tech") }),
    game("fr-4", { team1: team(6, "Tennessee"), team2: team(11, "Iowa") }),
  ],
  quarterfinals: [
    game("qf-1", { bowlName: "Chick-fil-A Peach Bowl", team1: team(1, "Georgia"), team2Source: "Winner 8/9" }),
    game("qf-2", { bowlName: "Rose Bowl", team1: team(4, "Wake Forest"), team2Source: "Winner 5/12" }),
    game("qf-3", { bowlName: "Vrbo Fiesta Bowl", team1: team(2, "Utah"), team2Source: "Winner 7/10" }),
    game("qf-4", { bowlName: "Goodyear Cotton Bowl Classic", team1: team(3, "Notre Dame"), team2Source: "Winner 6/11" }),
  ],
  semifinals: [
    game("sf-1", { bowlName: "Capital One Orange Bowl" }),
    game("sf-2", { bowlName: "Allstate Sugar Bowl" }),
  ],
  championship: game("ncg"),
};

function renderBracket(bracket) {
  return render(
    <MemoryRouter>
      <CFPBracket bracket={bracket} seasonYear={2026} />
    </MemoryRouter>
  );
}

test("draws all four rounds with seeds, team links and bowl names", () => {
  renderBracket(bracket2026);

  for (const label of ["First Round", "Quarterfinals", "Semifinals", "Championship"]) {
    expect(screen.getByRole("heading", { name: label })).toBeInTheDocument();
  }

  expect(screen.getByRole("link", { name: "Boise State" })).toHaveAttribute(
    "href",
    "/app/sport/football/ncaa/team/boise-state/2026"
  );
  expect(within(screen.getByTestId("cfp-team-fs-12")).getByText("12")).toBeInTheDocument();

  expect(screen.getByText(/Vrbo Fiesta Bowl/)).toBeInTheDocument();
  expect(screen.getByText(/National Championship/)).toBeInTheDocument();
});

test("labels TBD slots with where the team comes from, or TBD when unknown", () => {
  renderBracket(bracket2026);

  expect(screen.getByText("Winner 8/9")).toBeInTheDocument();
  expect(screen.getByText("Winner 6/11")).toBeInTheDocument();
  // Two semifinals and the title game: six unknown slots.
  expect(screen.getAllByText("TBD")).toHaveLength(6);
});

test("shows scores and marks the winner and loser of a final game", () => {
  const finished = {
    ...bracket2026,
    firstRound: [
      game("fr-1", {
        isFinal: true,
        team1: team(8, "BYU", { score: 17 }),
        team2: team(9, "Indiana", { score: 24, isWinner: true }),
      }),
    ],
  };

  renderBracket(finished);

  const indiana = screen.getByTestId("cfp-team-fs-9");
  const byu = screen.getByTestId("cfp-team-fs-8");

  expect(within(indiana).getByText("24")).toBeInTheDocument();
  expect(indiana).toHaveClass("cfp-team--winner");
  expect(within(byu).getByText("17")).toBeInTheDocument();
  expect(byu).toHaveClass("cfp-team--loser");
});

test("leaves out rounds with no games (4-team era)", () => {
  renderBracket({
    seasonYear: 2023,
    firstRound: [],
    quarterfinals: [],
    semifinals: [game("sf-1", { team1: team(1, "Michigan"), team2: team(4, "Alabama") })],
    championship: game("ncg"),
  });

  expect(screen.queryByRole("heading", { name: "First Round" })).not.toBeInTheDocument();
  expect(screen.queryByRole("heading", { name: "Quarterfinals" })).not.toBeInTheDocument();
  expect(screen.getByRole("heading", { name: "Semifinals" })).toBeInTheDocument();
});

test("renders nothing for an empty bracket", () => {
  const { container } = renderBracket({
    seasonYear: 2026,
    firstRound: [],
    quarterfinals: [],
    semifinals: [],
    championship: null,
  });

  expect(container).toBeEmptyDOMElement();
});
