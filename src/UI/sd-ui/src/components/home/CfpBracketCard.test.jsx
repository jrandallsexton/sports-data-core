import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import CfpBracketCard from "./CfpBracketCard";
import SeasonApi from "../../api/seasonApi";

vi.mock("../../api/seasonApi", () => ({
  default: {
    getCurrentSeason: vi.fn(),
    getCfpBracket: vi.fn(),
  },
}));

vi.mock("../../contexts/ThemeContext", () => ({
  useTheme: () => ({ theme: "dark" }),
}));

const emptyBracket = {
  seasonYear: 2026,
  firstRound: [],
  quarterfinals: [],
  semifinals: [],
  championship: null,
};

const bracket = {
  ...emptyBracket,
  firstRound: [
    {
      contestId: "fr-1",
      bowlName: null,
      startDateUtc: "2026-12-19T01:00:00Z",
      isFinal: false,
      team1: { franchiseSeasonId: "a", seed: 8, name: "BYU", slug: "byu-cougars" },
      team2: { franchiseSeasonId: "b", seed: 9, name: "Indiana", slug: "indiana-hoosiers" },
    },
  ],
};

function renderCard() {
  return render(
    <MemoryRouter>
      <CfpBracketCard />
    </MemoryRouter>
  );
}

beforeEach(() => {
  vi.clearAllMocks();
  SeasonApi.getCurrentSeason.mockResolvedValue({ data: { seasonYear: 2026 } });
});

test("shows the bracket for the current season with a link to the rankings", async () => {
  SeasonApi.getCfpBracket.mockResolvedValue({ data: bracket });

  renderCard();

  expect(await screen.findByText("COLLEGE FOOTBALL PLAYOFF")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "BYU" })).toBeInTheDocument();
  expect(screen.getByRole("link", { name: /CFP rankings/ })).toHaveAttribute(
    "href",
    "/app/sport/football/ncaa/rankings/2026"
  );
  expect(SeasonApi.getCfpBracket).toHaveBeenCalledWith(2026, "football", "ncaa");
});

test("renders nothing when the season has no CFP games", async () => {
  SeasonApi.getCfpBracket.mockResolvedValue({ data: emptyBracket });

  const { container } = renderCard();

  await waitFor(() => expect(SeasonApi.getCfpBracket).toHaveBeenCalled());
  expect(container).toBeEmptyDOMElement();
});

test("renders nothing when the request fails", async () => {
  SeasonApi.getCfpBracket.mockRejectedValue(new Error("boom"));

  const { container } = renderCard();

  await waitFor(() => expect(SeasonApi.getCfpBracket).toHaveBeenCalled());
  expect(container).toBeEmptyDOMElement();
});
