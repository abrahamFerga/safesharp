fn items(list: &Vec<i32>) -> impl Iterator<Item = i32> + '_ {
    list.iter().copied()
}

fn take(_list: Vec<i32>) {}

fn main() {
    let list = vec![1];
    let items = items(&list);
    take(list);
    for x in items {
        println!("{x}");
    }
}
