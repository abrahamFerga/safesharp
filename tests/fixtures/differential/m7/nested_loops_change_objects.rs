struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
struct Team { groups: Vec<Vec<Box<Item>>> }
impl Team {
    fn Raise(&mut self, amount: i32) { for group in &mut self.groups { for i in group { i.Value += amount; } } }
}
fn Sum(groups: &Vec<Vec<Box<Item>>>) -> i32 {
    let mut sum = 0;
    for group in groups { for i in group { sum += i.Value; } }
    sum
}
fn main() {
    let mut team = Team { groups: Vec::new() };
    team.groups.push(vec![item(1), item(2)]);
    team.groups.push(vec![item(3)]);
    team.Raise(5);
    print!("{}\r\n", Sum(&team.groups));
    let mut groups = vec![vec![item(1)], vec![item(2)]];
    let first = &mut groups[0];
    for i in first { i.Value = 100; }
    print!("{}\r\n", Sum(&groups));
    for group in &mut groups { let last = group.last_mut().unwrap(); last.Value += 1; }
    print!("{}\r\n", Sum(&groups));
    let mut rows: Vec<Option<Vec<Option<Box<Item>>>>> = vec![Some(vec![Some(item(4)), None]), None];
    for row in &mut rows { if let Some(row) = row { for i in row { if let Some(i) = i { i.Value -= 7; } } } }
    std::process::exit(rows[0].as_ref().unwrap()[0].as_ref().unwrap().Value);
}
