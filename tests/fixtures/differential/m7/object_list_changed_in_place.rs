#![allow(unused, non_snake_case)]
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
struct Team { items: Vec<Box<Item>> }
impl Team {
    fn new() -> Box<Team> { Box::new(Team { items: Vec::new() }) }
    fn Total(&self) -> i32 { Self::Sum(&self.items) }
    fn at_mut(&mut self, index: usize) -> &mut Item { &mut self.items[index] }
    fn at(&self, index: usize) -> &Item { &self.items[index] }
    fn Add(&mut self, item: Box<Item>) { self.items.push(item); }
    fn best(&self) -> usize {
        let mut best = 0;
        for i in 1..self.items.len() { if self.items[i].Value > self.items[best].Value { best = i; } }
        best
    }
    fn Largest(&self) -> &Item { &self.items[self.best()] }
    fn Largest_mut(&mut self) -> &mut Item { let best = self.best(); &mut self.items[best] }
    fn Double(&mut self) { for item in &mut self.items { item.Value *= 2; } }
    fn Sum(items: &Vec<Box<Item>>) -> i32 { let mut sum = 0; for item in items { sum += item.Value; } sum }
}
fn Increase(value: &mut i32) { *value += 1000; }
fn Read(item: &Item) -> i32 { item.Value }
fn Run() -> i32 {
    let mut list = vec![item(1), item(2)];
    list[0].Value += 1;
    list[0].Value += 5;
    let other = list[0].Value;
    list[1].Value = other;
    Increase(&mut list[1].Value);
    let second = &mut list[1];
    second.Value += 1;
    println!("{}", Read(second));
    println!("{}", list[0].Value + list[1].Value);
    let mut team = Team::new();
    team.Add(item(3));
    team.Add(item(5));
    team.Add(item(4));
    team.Largest_mut().Value = 1;
    team.Double();
    team.at_mut(2).Value += 1;
    println!("{}", team.Total());
    println!("{}", team.Largest().Id);
    return team.at(1).Value;
}
fn main() { std::process::exit(Run()); }
