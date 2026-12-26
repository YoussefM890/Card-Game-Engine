game("War", modules=["variables"])
look(theme="felt", table="walnut", card_back="felt-gold", card_face="four-colour")

# ---- Players
Player_1 = Player("Bottom player", team=None)
Player_2 = Player("Top player", sits=top, team=None)

# ---- Board: one line per cell (row and column count from 1)
board(rows=3, columns=5)
P2_Deck = Cell(row=1, column=1, label="P2 Deck", sees=nobody)
P2_Battle = Cell(row=1, column=2, wide=3, label="P2 Battle", sees=everyone, layout="row", outline="always")
P2_Won_cards = Cell(row=1, column=5, label="P2 Won cards", sees=nobody)
P1_Won_cards = Cell(row=3, column=1, label="P1 Won cards", sees=nobody)
P1_Battle = Cell(row=3, column=2, wide=3, label="P1 Battle", sees=everyone, layout="row", outline="always")
P1_Deck = Cell(row=3, column=5, label="P1 Deck", sees=nobody)

# ---- Deck
deck = standard_52(starts_at=P1_Deck)

# ---- Who may move cards by hand
hand_moves = nobody

# ---- Variables (each on its owner: game, player, team or card)
player.Cards_Left = Number(0, shown_as="Cards")
game.Cards_up = YesNo(No, seen_by=nobody)
card.Strength = Number(this.Rank, seen_by=nobody, exceptions={this.Rank == Ace: 14})

# ---- Player actions: buttons and card clicks (made once; rules start from them with @when)
Battle = PlayerAction("Both players turn over their top card",
    shown_to=[Player_1, Player_2],
    available_when=game.Cards_up == No and cards(P1_Deck) > 0 and cards(P2_Deck) > 0)

# ---- Rules: each starts from its @when

@when(game_starts)
def shuffle_and_deal_26_cards():
    "Shuffle and deal 26 cards each"
    shuffle(P1_Deck)
    move_cards(P1_Deck, P2_Deck, count=26)
    Player_1.Cards_Left = cards(P1_Deck, P1_Won_cards)
    Player_2.Cards_Left = cards(P2_Deck, P2_Won_cards)
    game.Cards_up = No

@when(Battle, finish_first=True)
def battle():
    "Battle: both turn over their top card, then hold them up for a moment"
    move_cards(P1_Deck, P1_Battle, visibility=visible)
    move_cards(P2_Deck, P2_Battle, visibility=visible)
    pause(1.2)
    game.Cards_up = Yes

@when(game.Cards_up == Yes, finish_first=True)
def compare_the_top_cards():
    "Compare the top cards"
    if P1_Battle.top.Strength > P2_Battle.top.Strength:
        "Player 1 has the stronger card"
        show_message(f"{P1_Battle.top.Name} beats {P2_Battle.top.Name}: Player 1 takes the cards")
        move_cards(P2_Battle, P1_Won_cards, count=all)
        move_cards(P1_Battle, P1_Won_cards, count=all)
        Player_1.Cards_Left = cards(P1_Deck, P1_Won_cards)
        Player_2.Cards_Left = cards(P2_Deck, P2_Won_cards)
        game.Cards_up = No
    elif P2_Battle.top.Strength > P1_Battle.top.Strength:
        "Player 2 has the stronger card"
        show_message(f"{P2_Battle.top.Name} beats {P1_Battle.top.Name}: Player 2 takes the cards")
        move_cards(P2_Battle, P2_Won_cards, count=all)
        move_cards(P1_Battle, P2_Won_cards, count=all)
        Player_1.Cards_Left = cards(P1_Deck, P1_Won_cards)
        Player_2.Cards_Left = cards(P2_Deck, P2_Won_cards)
        game.Cards_up = No
    elif P1_Battle.top.Strength == P2_Battle.top.Strength:
        "Same strength: war"
        show_message(f"Two {P1_Battle.top.Rank}s: 3 cards each go face down, then battle again", title="War!", style=big_in_the_middle)
        move_cards(P1_Deck, P1_Battle, count=3, visibility=hidden)
        move_cards(P2_Deck, P2_Battle, count=3, visibility=hidden)
        game.Cards_up = No

@when(cards(P1_Deck) == 0 and cards(P1_Won_cards) > 0)
def player_1_reuses_won_cards():
    "Player 1 reuses won cards"
    move_cards(P1_Won_cards, P1_Deck, count=all, visibility=hidden)
    shuffle(P1_Deck)

@when(cards(P2_Deck) == 0 and cards(P2_Won_cards) > 0)
def player_2_reuses_won_cards():
    "Player 2 reuses won cards"
    move_cards(P2_Won_cards, P2_Deck, count=all, visibility=hidden)
    shuffle(P2_Deck)

@when(game.Cards_up == No and cards(P2_Deck, P2_Won_cards) == 0 and cards(P1_Deck, P1_Won_cards) > 0)
def player_1_wins():
    "Player 1 wins"
    end_game(title="Player 1 wins!", text="Player 2 can't turn a card over.", winners=Player_1)

@when(game.Cards_up == No and cards(P1_Deck, P1_Won_cards) == 0 and cards(P2_Deck, P2_Won_cards) > 0)
def player_2_wins():
    "Player 2 wins"
    end_game(title="Player 2 wins!", text="Player 1 can't turn a card over.", winners=Player_2)

@when(game.Cards_up == No and cards(P1_Deck, P1_Won_cards, P2_Deck, P2_Won_cards) == 0)
def both_ran_out():
    "Both ran out: a draw"
    end_game(title="A draw!", text="A war took both players' last cards.", no_winner=a_draw)

# ---- Checks Simulate runs after every move
always("Every card is somewhere", cards(P2_Deck, P2_Battle, P2_Won_cards, P1_Won_cards, P1_Battle, P1_Deck) == 52)
